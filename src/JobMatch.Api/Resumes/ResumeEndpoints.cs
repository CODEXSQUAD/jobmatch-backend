using JobMatch.Api.Auth;
using JobMatch.Api.Common;
using JobMatch.Application.Resumes;
using JobMatch.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace JobMatch.Api.Resumes;

public static class ResumeEndpoints
{
    public static IEndpointRouteBuilder MapResumeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api")
            .WithTags("Resume")
            .RequireAuthorization("Candidate");

        group.MapGet("/resume/me", GetAsync)
            .WithName("getMyResume")
            .Produces<ResumeDto>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/resume/me", PutAsync)
            .WithName("putMyResume")
            .Produces<ResumeDto>()
            .Produces<ApiError>(StatusCodes.Status400BadRequest);

        return endpoints;
    }

    private static async Task<IResult> GetAsync(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IResumeService resumeService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId))
        {
            return Results.NotFound(new ApiError("resume_not_found", "Резюме ещё не заполнено."));
        }

        var result = await resumeService.GetMineAsync(userId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> PutAsync(
        UpsertResumeCommand input,
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        IResumeService resumeService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, userManager, out var userId))
        {
            return Results.NotFound(new ApiError("profile_not_found", "Профиль соискателя не найден."));
        }

        var result = await resumeService.UpsertMineAsync(userId, input, cancellationToken);
        return result.ToHttpResult();
    }

    private static bool TryGetUserId(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        out Guid userId) =>
        Guid.TryParse(userManager.GetUserId(context.User), out userId);
}
