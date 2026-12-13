using JobMatch.Application.Common;
using JobMatch.Application.Employers;
using JobMatch.Application.Vacancies;
using JobMatch.Domain;
using JobMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JobMatch.Infrastructure.Employers;

public sealed class EmployerService(JobMatchDbContext dbContext) : IEmployerService
{
    public async Task<ServiceResult<VacancyDetailDto>> GetPublishedVacancyAsync(
        Guid vacancyId,
        CancellationToken cancellationToken = default)
    {
        var vacancy = await dbContext.Vacancies
            .Include(item => item.Company)
            .SingleOrDefaultAsync(item => item.Id == vacancyId && item.Status == VacancyStatus.Published, cancellationToken);

        return vacancy is null
            ? ServiceResult<VacancyDetailDto>.NotFound("vacancy_not_found", "Опубликованная вакансия не найдена.")
            : ServiceResult<VacancyDetailDto>.Ok(ToVacancyDto(vacancy));
    }

    public async Task<ServiceResult<CompanyDto>> GetMyCompanyAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var company = await FindCompanyAsync(userId, cancellationToken);
        return company is null
            ? ServiceResult<CompanyDto>.NotFound("company_not_found", "Компания ещё не заполнена.")
            : ServiceResult<CompanyDto>.Ok(ToCompanyDto(company));
    }

    public async Task<ServiceResult<CompanyDto>> UpsertMyCompanyAsync(
        Guid userId,
        UpsertCompanyCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateCompany(command);
        if (validation is not null)
        {
            return ServiceResult<CompanyDto>.Validation("validation_error", validation);
        }

        var company = await FindCompanyAsync(userId, cancellationToken);
        if (company is null)
        {
            company = new Company();
            company.Member = new CompanyMember { Company = company, UserId = userId };
            dbContext.Companies.Add(company);
        }

        company.UpdateDetails(command.Name, command.Description, command.City);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<CompanyDto>.Ok(ToCompanyDto(company));
    }

    public async Task<IReadOnlyList<VacancyDetailDto>> ListMyVacanciesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var company = await FindCompanyAsync(userId, cancellationToken);
        if (company is null) return [];

        var vacancies = await dbContext.Vacancies
            .Include(item => item.Company)
            .Where(item => item.CompanyId == company.Id)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return vacancies.Select(ToVacancyDto).ToArray();
    }

    public async Task<ServiceResult<VacancyDetailDto>> CreateVacancyAsync(
        Guid userId,
        UpsertVacancyCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateVacancy(command);
        if (validation is not null)
        {
            return ServiceResult<VacancyDetailDto>.Validation("validation_error", validation);
        }

        var company = await FindCompanyAsync(userId, cancellationToken);
        if (company is null)
        {
            return ServiceResult<VacancyDetailDto>.Conflict("company_required", "Сначала заполните компанию.");
        }

        var vacancy = new Vacancy { Company = company, CompanyId = company.Id };
        vacancy.UpdateDraft(
            command.Title,
            command.Description,
            command.Requirements,
            command.City,
            command.WorkFormat,
            command.SalaryFrom,
            command.SalaryTo);
        dbContext.Vacancies.Add(vacancy);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<VacancyDetailDto>.Created(ToVacancyDto(vacancy));
    }

    public async Task<ServiceResult<VacancyDetailDto>> UpdateVacancyAsync(
        Guid userId,
        Guid vacancyId,
        UpsertVacancyCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateVacancy(command);
        if (validation is not null)
        {
            return ServiceResult<VacancyDetailDto>.Validation("validation_error", validation);
        }

        var vacancy = await FindOwnedVacancyAsync(vacancyId, userId, cancellationToken);
        if (vacancy is null)
        {
            return ServiceResult<VacancyDetailDto>.NotFound("vacancy_not_found", "Вакансия не найдена.");
        }

        try
        {
            vacancy.UpdateDraft(
                command.Title,
                command.Description,
                command.Requirements,
                command.City,
                command.WorkFormat,
                command.SalaryFrom,
                command.SalaryTo);
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<VacancyDetailDto>.Conflict(ex.Code, ex.Message);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<VacancyDetailDto>.Ok(ToVacancyDto(vacancy));
    }

    public async Task<ServiceResult<VacancyDetailDto>> PublishVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default)
    {
        var vacancy = await FindOwnedVacancyAsync(vacancyId, userId, cancellationToken);
        if (vacancy is null)
        {
            return ServiceResult<VacancyDetailDto>.NotFound("vacancy_not_found", "Вакансия не найдена.");
        }

        try
        {
            vacancy.Publish();
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<VacancyDetailDto>.Conflict(ex.Code, ex.Message);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<VacancyDetailDto>.Ok(ToVacancyDto(vacancy));
    }

    public async Task<ServiceResult<VacancyDetailDto>> CloseVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default)
    {
        var vacancy = await FindOwnedVacancyAsync(vacancyId, userId, cancellationToken);
        if (vacancy is null)
        {
            return ServiceResult<VacancyDetailDto>.NotFound("vacancy_not_found", "Вакансия не найдена.");
        }

        try
        {
            vacancy.Close();
        }
        catch (DomainRuleException ex)
        {
            return ServiceResult<VacancyDetailDto>.Conflict(ex.Code, ex.Message);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceResult<VacancyDetailDto>.Ok(ToVacancyDto(vacancy));
    }

    private async Task<Company?> FindCompanyAsync(Guid userId, CancellationToken cancellationToken) =>
        await dbContext.Companies
            .Include(item => item.Member)
            .SingleOrDefaultAsync(item => item.Member != null && item.Member.UserId == userId, cancellationToken);

    private async Task<Vacancy?> FindOwnedVacancyAsync(Guid vacancyId, Guid userId, CancellationToken cancellationToken)
    {
        var company = await FindCompanyAsync(userId, cancellationToken);
        if (company is null) return null;

        return await dbContext.Vacancies
            .Include(item => item.Company)
            .SingleOrDefaultAsync(item => item.Id == vacancyId && item.CompanyId == company.Id, cancellationToken);
    }

    private static string? ValidateCompany(UpsertCompanyCommand input) =>
        string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 200 ? "Укажите название компании длиной до 200 символов." :
        string.IsNullOrWhiteSpace(input.Description) ? "Добавьте описание компании." :
        string.IsNullOrWhiteSpace(input.City) || input.City.Trim().Length > 120 ? "Укажите город длиной до 120 символов." : null;

    private static string? ValidateVacancy(UpsertVacancyCommand input) =>
        string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 200 ? "Укажите название вакансии длиной до 200 символов." :
        string.IsNullOrWhiteSpace(input.Description) ? "Добавьте описание вакансии." :
        string.IsNullOrWhiteSpace(input.Requirements) ? "Добавьте требования." :
        string.IsNullOrWhiteSpace(input.City) || input.City.Trim().Length > 120 ? "Укажите город длиной до 120 символов." :
        input.SalaryFrom < 0 || input.SalaryTo < 0 || (input.SalaryFrom is not null && input.SalaryTo is not null && input.SalaryFrom > input.SalaryTo) ? "Проверьте диапазон зарплаты." : null;

    private static CompanyDto ToCompanyDto(Company company) =>
        new(company.Id, company.Name, company.Description, company.City);

    private static VacancyDetailDto ToVacancyDto(Vacancy vacancy) =>
        new(
            vacancy.Id,
            vacancy.Title,
            vacancy.Description,
            vacancy.Requirements,
            vacancy.City,
            vacancy.WorkFormat,
            vacancy.SalaryFrom,
            vacancy.SalaryTo,
            vacancy.Status.ToString(),
            new CompanySummaryDto(vacancy.CompanyId, vacancy.Company.Name),
            vacancy.PublishedAt);
}
