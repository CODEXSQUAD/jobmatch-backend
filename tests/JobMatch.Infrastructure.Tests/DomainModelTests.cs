using JobMatch.Domain;

namespace JobMatch.Infrastructure.Tests;

public sealed class DomainModelTests
{
    [Fact]
    public void Vacancy_Lifecycle_FollowsDraftPublishedClosedInvariants()
    {
        var vacancy = new Vacancy();
        var publishedAt = new DateTimeOffset(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);
        var closedAt = publishedAt.AddHours(5);

        Assert.Equal(VacancyStatus.Draft, vacancy.Status);
        Assert.False(vacancy.CanAcceptApplications);

        vacancy.UpdateDraft("  Backend C# ", " Описание ", " Требования ", " Москва ", WorkFormat.Remote, 150_000, 220_000, publishedAt.AddHours(-1));
        Assert.Equal("Backend C#", vacancy.Title);
        Assert.Equal("Москва", vacancy.City);

        var closeDraftError = Assert.Throws<DomainRuleException>(() => vacancy.Close(closedAt));
        Assert.Equal("invalid_vacancy_status", closeDraftError.Code);

        vacancy.Publish(publishedAt);
        Assert.Equal(VacancyStatus.Published, vacancy.Status);
        Assert.Equal(publishedAt, vacancy.PublishedAt);
        Assert.True(vacancy.CanAcceptApplications);

        var editPublishedError = Assert.Throws<DomainRuleException>(() =>
            vacancy.UpdateDraft("Другое", "Описание", "Требования", "Москва", WorkFormat.Office, null, null));
        Assert.Equal("vacancy_not_draft", editPublishedError.Code);

        var republishError = Assert.Throws<DomainRuleException>(() => vacancy.Publish(closedAt));
        Assert.Equal("invalid_vacancy_status", republishError.Code);

        vacancy.Close(closedAt);
        Assert.Equal(VacancyStatus.Closed, vacancy.Status);
        Assert.Equal(closedAt, vacancy.ClosedAt);
        Assert.False(vacancy.CanAcceptApplications);

        var closeAgainError = Assert.Throws<DomainRuleException>(() => vacancy.Close(closedAt.AddHours(1)));
        Assert.Equal("invalid_vacancy_status", closeAgainError.Code);
    }

    [Fact]
    public void JobApplication_EnforcesValidStatusTransitionsAndWithdrawal()
    {
        var application = new JobApplication();
        Assert.Equal(ApplicationStatus.Submitted, application.Status);

        application.TransitionTo(ApplicationStatus.Viewed);
        Assert.Equal(ApplicationStatus.Viewed, application.Status);

        application.TransitionTo(ApplicationStatus.Invited);
        Assert.Equal(ApplicationStatus.Invited, application.Status);

        var backwardError = Assert.Throws<DomainRuleException>(() => application.TransitionTo(ApplicationStatus.Viewed));
        Assert.Equal("invalid_application_status", backwardError.Code);

        application.TransitionTo(ApplicationStatus.Rejected);
        Assert.Equal(ApplicationStatus.Rejected, application.Status);

        var withdrawRejectedError = Assert.Throws<DomainRuleException>(() => application.Withdraw());
        Assert.Equal("invalid_application_status", withdrawRejectedError.Code);

        var secondApplication = new JobApplication();
        secondApplication.Withdraw();
        Assert.Equal(ApplicationStatus.Withdrawn, secondApplication.Status);

        var transitionWithdrawnError = Assert.Throws<DomainRuleException>(() => secondApplication.TransitionTo(ApplicationStatus.Invited));
        Assert.Equal("invalid_application_status", transitionWithdrawnError.Code);
    }

    [Fact]
    public void CreditAccount_EnforcesDailyResetAndDebitLimits()
    {
        var day1 = new DateOnly(2026, 11, 10);
        var day2 = new DateOnly(2026, 11, 11);

        Assert.Throws<DomainRuleException>(() => CreditAccount.Create(day1, dailyLimit: 0));
        Assert.Throws<DomainRuleException>(() => CreditAccount.Create(day1, dailyLimit: 5, initialBalance: 6));

        var account = CreditAccount.Create(day1, dailyLimit: 2);
        Assert.Equal(2, account.GetAvailableBalance(day1));
        Assert.Null(account.ResetIfNeeded(day1));

        var firstDebit = account.DebitForApplication(new JobApplication());
        Assert.Equal(CreditTransactionType.Debit, firstDebit.Type);
        Assert.Equal(1, firstDebit.Amount);
        Assert.Equal(1, account.Balance);
        Assert.Equal(1, account.Version);

        account.DebitForApplication(new JobApplication());
        Assert.Equal(0, account.Balance);

        var exhaustedError = Assert.Throws<DomainRuleException>(() => account.DebitForApplication(new JobApplication()));
        Assert.Equal("credit_limit_exhausted", exhaustedError.Code);

        Assert.Equal(2, account.GetAvailableBalance(day2));
        var reset = account.ResetIfNeeded(day2);
        Assert.NotNull(reset);
        Assert.Equal(CreditTransactionType.DailyReset, reset!.Type);
        Assert.Equal(2, reset.Amount);
        Assert.Equal(2, account.Balance);
        Assert.Equal(day2, account.PeriodDate);
    }
}
