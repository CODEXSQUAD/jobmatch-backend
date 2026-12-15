using System.Text.Json;
using JobMatch.Application.Common;
using JobMatch.Application.Resumes;

namespace JobMatch.Application.Applications;

public sealed record ApplicationDto(
    Guid Id,
    Guid VacancyId,
    string VacancyTitle,
    string Status,
    string? CoverLetter,
    JsonElement ResumeSnapshot,
    int SnapshotVersion,
    DateTimeOffset SubmittedAt);

public sealed record CreditBalanceDto(
    DateOnly PeriodDate,
    int Balance,
    int DailyLimit);

public interface IApplicationService
{
    Task<ServiceResult<ApplicationDto>> CreateAsync(
        Guid userId,
        Guid vacancyId,
        string idempotencyKey,
        string? coverLetter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApplicationDto>> ListMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ApplicationDto>> WithdrawAsync(
        Guid userId,
        Guid applicationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CreditBalanceDto>> GetMyCreditsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<ApplicationDto>>> ListForVacancyAsync(
        Guid userId,
        Guid vacancyId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ApplicationDto>> UpdateStatusAsync(
        Guid userId,
        Guid applicationId,
        string? status,
        CancellationToken cancellationToken = default);
}

public static class ResumeSnapshotJson
{
    public const int CurrentVersion = 2;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static JsonDocument Serialize(ResumeDto snapshot) =>
        JsonSerializer.SerializeToDocument(snapshot, SerializerOptions);

    public static JsonElement Normalize(JsonElement snapshot)
    {
        var model = snapshot.Deserialize<ResumeDto>(SerializerOptions);
        return model is null
            ? snapshot.Clone()
            : JsonSerializer.SerializeToElement(model, SerializerOptions);
    }
}
