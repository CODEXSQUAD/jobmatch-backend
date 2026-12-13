using System.Text.Json;

namespace JobMatch.Domain;

public sealed class CandidateProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? City { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Resume? Resume { get; set; }
    public CreditAccount? CreditAccount { get; set; }
    public ICollection<JobApplication> Applications { get; set; } = [];
}

public sealed class Resume
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CandidateProfileId { get; set; }
    public string DesiredPosition { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public ICollection<WorkExperience> WorkExperiences { get; set; } = [];
    public ICollection<Education> Educations { get; set; } = [];
    public ICollection<ResumeSkill> ResumeSkills { get; set; } = [];
    public ICollection<JobApplication> Applications { get; set; } = [];
}

public sealed class WorkExperience
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResumeId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public DateOnly StartedOn { get; set; }
    public DateOnly? EndedOn { get; set; }
    public string? Description { get; set; }
    public Resume Resume { get; set; } = null!;
}

public sealed class Education
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ResumeId { get; set; }
    public string Institution { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string? Degree { get; set; }
    public short? GraduationYear { get; set; }
    public Resume Resume { get; set; } = null!;
}

public sealed class Skill
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public ICollection<ResumeSkill> ResumeSkills { get; set; } = [];
    public ICollection<VacancySkill> VacancySkills { get; set; } = [];
}

public sealed class ResumeSkill
{
    public Guid ResumeId { get; set; }
    public Guid SkillId { get; set; }
    public Resume Resume { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}

public sealed class Company
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public CompanyMember? Member { get; set; }
    public ICollection<Vacancy> Vacancies { get; set; } = [];

    public void UpdateDetails(string name, string description, string city, DateTimeOffset? now = null)
    {
        Name = name.Trim();
        Description = description.Trim();
        City = city.Trim();
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }
}

public sealed class CompanyMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public CompanyMemberRole MemberRole { get; set; } = CompanyMemberRole.Owner;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Company Company { get; set; } = null!;
}

public sealed class Vacancy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Requirements { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public WorkFormat WorkFormat { get; set; }
    public int? SalaryFrom { get; set; }
    public int? SalaryTo { get; set; }
    public VacancyStatus Status { get; private set; } = VacancyStatus.Draft;
    public DateTimeOffset? PublishedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Company Company { get; set; } = null!;
    public ICollection<VacancySkill> VacancySkills { get; set; } = [];
    public ICollection<JobApplication> Applications { get; set; } = [];

    public bool CanAcceptApplications => Status == VacancyStatus.Published;

    public void UpdateDraft(
        string title,
        string description,
        string requirements,
        string city,
        WorkFormat workFormat,
        int? salaryFrom,
        int? salaryTo,
        DateTimeOffset? now = null)
    {
        if (Status != VacancyStatus.Draft)
        {
            throw new DomainRuleException("vacancy_not_draft", "Редактировать можно только черновик.");
        }

        Title = title.Trim();
        Description = description.Trim();
        Requirements = requirements.Trim();
        City = city.Trim();
        WorkFormat = workFormat;
        SalaryFrom = salaryFrom;
        SalaryTo = salaryTo;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    public void Publish(DateTimeOffset? now = null)
    {
        if (Status != VacancyStatus.Draft)
        {
            throw new DomainRuleException("invalid_vacancy_status", "Опубликовать можно только черновик.");
        }

        var timestamp = now ?? DateTimeOffset.UtcNow;
        Status = VacancyStatus.Published;
        PublishedAt = timestamp;
        UpdatedAt = timestamp;
    }

    public void Close(DateTimeOffset? now = null)
    {
        if (Status != VacancyStatus.Published)
        {
            throw new DomainRuleException("invalid_vacancy_status", "Закрыть можно только опубликованную вакансию.");
        }

        var timestamp = now ?? DateTimeOffset.UtcNow;
        Status = VacancyStatus.Closed;
        ClosedAt = timestamp;
        UpdatedAt = timestamp;
    }
}

public sealed class VacancySkill
{
    public Guid VacancyId { get; set; }
    public Guid SkillId { get; set; }
    public Vacancy Vacancy { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}

public sealed class JobApplication
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CandidateProfileId { get; set; }
    public Guid ResumeId { get; set; }
    public Guid VacancyId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Submitted;
    public string? CoverLetter { get; set; }
    public JsonDocument ResumeSnapshot { get; set; } = null!;
    public int SnapshotVersion { get; set; } = 1;
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public Resume Resume { get; set; } = null!;
    public Vacancy Vacancy { get; set; } = null!;

    public void Withdraw(DateTimeOffset? now = null)
    {
        if (Status is ApplicationStatus.Rejected or ApplicationStatus.Withdrawn)
        {
            throw new DomainRuleException(
                "invalid_application_status",
                "Этот отклик уже находится в конечном статусе.");
        }

        Status = ApplicationStatus.Withdrawn;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    public void TransitionTo(ApplicationStatus target, DateTimeOffset? now = null)
    {
        var allowed = (Status, target) switch
        {
            (ApplicationStatus.Submitted, ApplicationStatus.Viewed) => true,
            (ApplicationStatus.Submitted or ApplicationStatus.Viewed, ApplicationStatus.Invited) => true,
            (ApplicationStatus.Submitted or ApplicationStatus.Viewed or ApplicationStatus.Invited, ApplicationStatus.Rejected) => true,
            _ => false,
        };

        if (!allowed)
        {
            throw new DomainRuleException(
                "invalid_application_status",
                "Недопустимый переход статуса отклика.");
        }

        Status = target;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }
}

public sealed class CreditAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CandidateProfileId { get; set; }
    public DateOnly PeriodDate { get; private set; }
    public int Balance { get; private set; }
    public int DailyLimit { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public ICollection<CreditTransaction> Transactions { get; set; } = [];

    private CreditAccount()
    {
    }

    public static CreditAccount Create(DateOnly periodDate, int dailyLimit = 5, int? initialBalance = null, DateTimeOffset? now = null)
    {
        if (dailyLimit <= 0)
        {
            throw new DomainRuleException("invalid_credit_limit", "Дневной лимит должен быть больше нуля.");
        }

        var balance = initialBalance ?? dailyLimit;
        if (balance < 0 || balance > dailyLimit)
        {
            throw new DomainRuleException("invalid_credit_balance", "Баланс откликов должен быть в пределах от 0 до дневного лимита.");
        }

        return new CreditAccount
        {
            PeriodDate = periodDate,
            DailyLimit = dailyLimit,
            Balance = balance,
            UpdatedAt = now ?? DateTimeOffset.UtcNow,
        };
    }

    public int GetAvailableBalance(DateOnly today) =>
        PeriodDate == today ? Balance : DailyLimit;

    public CreditTransaction? ResetIfNeeded(DateOnly today, DateTimeOffset? now = null)
    {
        if (PeriodDate == today)
        {
            return null;
        }

        var timestamp = now ?? DateTimeOffset.UtcNow;
        PeriodDate = today;
        Balance = DailyLimit;
        Version++;
        UpdatedAt = timestamp;

        var resetTransaction = new CreditTransaction
        {
            CreditAccount = this,
            Type = CreditTransactionType.DailyReset,
            Amount = DailyLimit,
            Reason = "daily_reset",
            CreatedAt = timestamp,
        };
        Transactions.Add(resetTransaction);
        return resetTransaction;
    }

    public CreditTransaction DebitForApplication(JobApplication application, DateTimeOffset? now = null)
    {
        if (Balance <= 0)
        {
            throw new DomainRuleException("credit_limit_exhausted", "Лимит откликов на сегодня исчерпан.");
        }

        var timestamp = now ?? DateTimeOffset.UtcNow;
        Balance--;
        Version++;
        UpdatedAt = timestamp;

        return new CreditTransaction
        {
            CreditAccount = this,
            Application = application,
            Type = CreditTransactionType.Debit,
            Amount = 1,
            Reason = "application",
            CreatedAt = timestamp,
        };
    }
}

public sealed class CreditTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CreditAccountId { get; set; }
    public Guid? ApplicationId { get; set; }
    public CreditTransactionType Type { get; set; }
    public int Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public CreditAccount CreditAccount { get; set; } = null!;
    public JobApplication? Application { get; set; }
}
