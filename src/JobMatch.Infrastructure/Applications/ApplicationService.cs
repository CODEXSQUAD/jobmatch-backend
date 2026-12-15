using JobMatch.Application.Applications;
using JobMatch.Application.Common;
using JobMatch.Domain;
using JobMatch.Infrastructure.Persistence;
using JobMatch.Infrastructure.Resumes;
using Microsoft.EntityFrameworkCore;

namespace JobMatch.Infrastructure.Applications;

public sealed class ApplicationService(JobMatchDbContext dbContext) : IApplicationService
{
    public async Task<ServiceResult<ApplicationDto>> CreateAsync(
        Guid userId,
        Guid vacancyId,
        string idempotencyKey,
        string? coverLetter,
        CancellationToken cancellationToken = default)
    {
        var key = idempotencyKey.Trim();
        if (key.Length is 0 or > 100)
        {
            return ServiceResult<ApplicationDto>.Validation(
                "validation_error",
                "Передайте Idempotency-Key длиной до 100 символов.");
        }

        var profile = await GetCandidateAsync(userId, includeResume: true, cancellationToken);
        if (profile?.Resume is null)
        {
            return ServiceResult<ApplicationDto>.Conflict("resume_required", "Сначала заполните резюме.");
        }

        var repeated = await dbContext.Applications
            .Include(item => item.Vacancy)
            .SingleOrDefaultAsync(item => item.CandidateProfileId == profile.Id && item.IdempotencyKey == key, cancellationToken);
        if (repeated is not null)
        {
            return repeated.VacancyId == vacancyId
                ? ServiceResult<ApplicationDto>.Ok(ToDto(repeated))
                : ServiceResult<ApplicationDto>.Conflict("idempotency_conflict", "Этот ключ уже использован для другого отклика.");
        }

        if (await dbContext.Applications.AnyAsync(item => item.CandidateProfileId == profile.Id && item.VacancyId == vacancyId, cancellationToken))
        {
            return ServiceResult<ApplicationDto>.Conflict("application_already_exists", "Вы уже откликались на эту вакансию.");
        }

        var vacancy = await dbContext.Vacancies.SingleOrDefaultAsync(item => item.Id == vacancyId, cancellationToken);
        if (vacancy is null || !vacancy.CanAcceptApplications)
        {
            return ServiceResult<ApplicationDto>.NotFound("vacancy_not_found", "Опубликованная вакансия не найдена.");
        }

        var account = profile.CreditAccount;
        if (account is null)
        {
            return ServiceResult<ApplicationDto>.Conflict("credit_account_not_found", "Счёт откликов не найден.");
        }

        var today = MoscowToday();
        account.ResetIfNeeded(today);

        var snapshot = ResumeService.ToDto(profile);
        var application = new JobApplication
        {
            CandidateProfile = profile,
            CandidateProfileId = profile.Id,
            Resume = profile.Resume,
            ResumeId = profile.Resume.Id,
            Vacancy = vacancy,
            VacancyId = vacancy.Id,
            IdempotencyKey = key,
            CoverLetter = string.IsNullOrWhiteSpace(coverLetter) ? null : coverLetter.Trim(),
            ResumeSnapshot = ResumeSnapshotJson.Serialize(snapshot),
            SnapshotVersion = ResumeSnapshotJson.CurrentVersion,
        };

        CreditTransaction debit;
        try
        {
            debit = account.DebitForApplication(application);
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<ApplicationDto>.Conflict(ex.Code, ex.Message);
        }

        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        dbContext.Applications.Add(application);
        dbContext.CreditTransactions.Add(debit);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            return ServiceResult<ApplicationDto>.Conflict(
                "application_conflict",
                "Отклик уже создан или лимит изменился. Обновите страницу.");
        }

        return ServiceResult<ApplicationDto>.Created(ToDto(application));
    }

    public async Task<IReadOnlyList<ApplicationDto>> ListMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetCandidateAsync(userId, includeResume: false, cancellationToken);
        if (profile is null) return [];

        var applications = await dbContext.Applications
            .Include(item => item.Vacancy)
            .Where(item => item.CandidateProfileId == profile.Id)
            .OrderByDescending(item => item.SubmittedAt)
            .ToListAsync(cancellationToken);

        return applications.Select(ToDto).ToArray();
    }

    public async Task<ServiceResult<ApplicationDto>> WithdrawAsync(
        Guid userId,
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetCandidateAsync(userId, includeResume: false, cancellationToken);
        var application = profile is null
            ? null
            : await dbContext.Applications
                .Include(item => item.Vacancy)
                .SingleOrDefaultAsync(
                item => item.Id == applicationId && item.CandidateProfileId == profile.Id,
                cancellationToken);
        if (application is null)
        {
            return ServiceResult<ApplicationDto>.NotFound("application_not_found", "Отклик не найден.");
        }

        try
        {
            application.Withdraw();
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<ApplicationDto>.Conflict(ex.Code, ex.Message);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<ApplicationDto>.Ok(ToDto(application));
    }

    public async Task<ServiceResult<CreditBalanceDto>> GetMyCreditsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetCandidateAsync(userId, includeResume: false, cancellationToken);
        var account = profile?.CreditAccount;
        if (account is null)
        {
            return ServiceResult<CreditBalanceDto>.NotFound("credit_account_not_found", "Счёт откликов не найден.");
        }

        var today = MoscowToday();
        var balance = account.GetAvailableBalance(today);
        return ServiceResult<CreditBalanceDto>.Ok(new CreditBalanceDto(today, balance, account.DailyLimit));
    }

    public async Task<ServiceResult<IReadOnlyList<ApplicationDto>>> ListForVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await GetEmployerCompanyIdAsync(userId, cancellationToken);
        if (companyId is null || !await dbContext.Vacancies.AnyAsync(item => item.Id == vacancyId && item.CompanyId == companyId, cancellationToken))
        {
            return ServiceResult<IReadOnlyList<ApplicationDto>>.NotFound("vacancy_not_found", "Вакансия не найдена.");
        }

        var applications = await dbContext.Applications
            .Include(item => item.Vacancy)
            .Where(item => item.VacancyId == vacancyId)
            .OrderByDescending(item => item.SubmittedAt)
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<ApplicationDto>>.Ok(applications.Select(ToDto).ToArray());
    }

    public async Task<ServiceResult<ApplicationDto>> UpdateStatusAsync(
        Guid userId,
        Guid applicationId,
        string? status,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<ApplicationStatus>(status, true, out var target) ||
            target is ApplicationStatus.Submitted or ApplicationStatus.Withdrawn)
        {
            return ServiceResult<ApplicationDto>.Validation(
                "validation_error",
                "Статус должен быть Viewed, Invited или Rejected.");
        }

        var companyId = await GetEmployerCompanyIdAsync(userId, cancellationToken);
        var application = companyId is null
            ? null
            : await dbContext.Applications
                .Include(item => item.Vacancy)
                .SingleOrDefaultAsync(item => item.Id == applicationId && item.Vacancy.CompanyId == companyId, cancellationToken);
        if (application is null)
        {
            return ServiceResult<ApplicationDto>.NotFound("application_not_found", "Отклик не найден.");
        }

        try
        {
            application.TransitionTo(target);
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<ApplicationDto>.Conflict(ex.Code, ex.Message);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<ApplicationDto>.Ok(ToDto(application));
    }

    private async Task<Guid?> GetEmployerCompanyIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await dbContext.CompanyMembers
            .Where(item => item.UserId == userId)
            .Select(item => (Guid?)item.CompanyId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<CandidateProfile?> GetCandidateAsync(
        Guid userId,
        bool includeResume,
        CancellationToken cancellationToken)
    {
        IQueryable<CandidateProfile> query = dbContext.CandidateProfiles.Include(item => item.CreditAccount);
        if (includeResume)
        {
            query = query
                .Include(item => item.Resume).ThenInclude(resume => resume!.WorkExperiences)
                .Include(item => item.Resume).ThenInclude(resume => resume!.Educations)
                .Include(item => item.Resume).ThenInclude(resume => resume!.ResumeSkills).ThenInclude(link => link.Skill);
        }

        return await query.SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
    }

    private static ApplicationDto ToDto(JobApplication application) => new(
        application.Id,
        application.VacancyId,
        application.Vacancy.Title,
        application.Status.ToString(),
        application.CoverLetter,
        ResumeSnapshotJson.Normalize(application.ResumeSnapshot.RootElement),
        application.SnapshotVersion,
        application.SubmittedAt);

    private static DateOnly MoscowToday()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time"); }
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
    }
}
