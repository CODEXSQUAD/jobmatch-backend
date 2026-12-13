using JobMatch.Application.Common;
using JobMatch.Application.Vacancies;
using JobMatch.Domain;

namespace JobMatch.Application.Employers;

public sealed record UpsertCompanyCommand(
    string Name,
    string Description,
    string City);

public sealed record CompanyDto(
    Guid Id,
    string Name,
    string Description,
    string City);

public sealed record UpsertVacancyCommand(
    string Title,
    string Description,
    string Requirements,
    string City,
    WorkFormat WorkFormat,
    int? SalaryFrom,
    int? SalaryTo);

public sealed record VacancyDetailDto(
    Guid Id,
    string Title,
    string Description,
    string Requirements,
    string City,
    WorkFormat WorkFormat,
    int? SalaryFrom,
    int? SalaryTo,
    string Status,
    CompanySummaryDto Company,
    DateTimeOffset? PublishedAt);

public interface IEmployerService
{
    Task<ServiceResult<VacancyDetailDto>> GetPublishedVacancyAsync(
        Guid vacancyId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CompanyDto>> GetMyCompanyAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CompanyDto>> UpsertMyCompanyAsync(
        Guid userId,
        UpsertCompanyCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VacancyDetailDto>> ListMyVacanciesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<VacancyDetailDto>> CreateVacancyAsync(
        Guid userId,
        UpsertVacancyCommand command,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<VacancyDetailDto>> UpdateVacancyAsync(
        Guid userId,
        Guid vacancyId,
        UpsertVacancyCommand command,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<VacancyDetailDto>> PublishVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<VacancyDetailDto>> CloseVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default);
}
