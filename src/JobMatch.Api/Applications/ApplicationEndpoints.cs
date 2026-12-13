using JobMatch.Api.Auth;
using JobMatch.Api.Common;
using JobMatch.Application.Applications;
using JobMatch.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace JobMatch.Api.Applications;

public static class ApplicationEndpoints
{
    public static IEndpointRouteBuilder MapApplicationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var candidate = endpoints.MapGroup("/api").WithTags("Applications").RequireAuthorization("Candidate");

        candidate.MapPost("/vacancies/{vacancyId:guid}/applications", CreateAsync)
            .WithName("createApplication")
            .Produces<ApplicationDto>(StatusCodes.Status201Created)
            .Produces<ApplicationDto>()
            .Produces<ApiError>(StatusCodes.Status409Conflict);
        candidate.MapGet("/applications/me", ListMineAsync)
            .WithName("listMyApplications")
            .Produces<ApplicationDto[]>();
        candidate.MapPost("/applications/{applicationId:guid}/withdraw", WithdrawAsync)
            .WithName("withdrawApplication")
            .Produces<ApplicationDto>()
            .Produces<ApiError>(StatusCodes.Status409Conflict);
        candidate.MapGet("/credits/me", GetCreditsAsync)
            .WithName("getMyCredits")
            .Produces<CreditBalanceDto>();

        var employer = endpoints.MapGroup("/api").WithTags("Applications").RequireAuthorization("Employer");
        employer.MapGet("/vacancies/{vacancyId:guid}/applications", ListForVacancyAsync)
            .WithName("listVacancyApplications")
            .Produces<ApplicationDto[]>();
        employer.MapPatch("/employer/applications/{applicationId:guid}/status", UpdateStatusAsync)
            .WithName("updateApplicationStatus")
            .Produces<ApplicationDto>()
            .Produces<ApiError>(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        Guid vacancyId,
        ApplicationInput input,
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Unauthorized();
        var key = context.Request.Headers["Idempotency-Key"].ToString();
        var result = await applicationService.CreateAsync(userId, vacancyId, key, input.CoverLetter, cancellationToken);
        return result.ToHttpResult(application => $"/api/applications/{application.Id}");
    }

    private static async Task<IResult> ListMineAsync(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Ok(Array.Empty<ApplicationDto>());
        var applications = await applicationService.ListMineAsync(userId, cancellationToken);
        return Results.Ok(applications);
    }

    private static async Task<IResult> WithdrawAsync(
        Guid applicationId,
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Unauthorized();
        var result = await applicationService.WithdrawAsync(userId, applicationId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GetCreditsAsync(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Unauthorized();
        var result = await applicationService.GetMyCreditsAsync(userId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListForVacancyAsync(
        Guid vacancyId,
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Unauthorized();
        var result = await applicationService.ListForVacancyAsync(userId, vacancyId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> UpdateStatusAsync(
        Guid applicationId,
        ApplicationStatusInput input,
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IApplicationService applicationService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId)) return Results.Unauthorized();
        var result = await applicationService.UpdateStatusAsync(userId, applicationId, input.Status, cancellationToken);
        return result.ToHttpResult();
    }

    private static bool TryGetUserId(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        out Guid userId) =>
        Guid.TryParse(userManager.GetUserId(context.User), out userId);
}

public sealed record ApplicationInput(string? CoverLetter);
public sealed record ApplicationStatusInput(string? Status);
