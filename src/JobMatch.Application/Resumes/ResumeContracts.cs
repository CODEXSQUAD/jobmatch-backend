using JobMatch.Application.Common;

namespace JobMatch.Application.Resumes;

public sealed record WorkExperienceDto(
    string CompanyName,
    string Position,
    DateOnly StartedOn,
    DateOnly? EndedOn,
    string? Description);

public sealed record EducationDto(
    string Institution,
    string Specialty,
    string? Degree,
    short? GraduationYear);

public sealed record UpsertResumeCommand(
    string FullName,
    string ContactEmail,
    string ContactPhone,
    string DesiredPosition,
    string Summary,
    string[] Skills,
    WorkExperienceDto[] WorkExperience,
    EducationDto[] Education);

public sealed record ResumeDto(
    string FullName,
    string ContactEmail,
    string ContactPhone,
    string DesiredPosition,
    string Summary,
    string[] Skills,
    WorkExperienceDto[] WorkExperience,
    EducationDto[] Education);

public interface IResumeService
{
    Task<ServiceResult<ResumeDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ResumeDto>> UpsertMineAsync(
        Guid userId,
        UpsertResumeCommand command,
        CancellationToken cancellationToken = default);
}
