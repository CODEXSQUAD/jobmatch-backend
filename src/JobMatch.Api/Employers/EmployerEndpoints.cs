using JobMatch.Api.Common;
using JobMatch.Application.Employers;
using JobMatch.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace JobMatch.Api.Employers;

public static class EmployerEndpoints
{
    public static IEndpointRouteBuilder MapEmployerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/vacancies/{vacancyId:guid}", GetPublishedVacancyAsync)
            .WithTags("Vacancies")
            .WithName("getVacancy")
            .Produces<VacancyDetailDto>();

        var employer = endpoints.MapGroup("/api").RequireAuthorization("Employer");
        employer.MapGet("/company/me", GetCompanyAsync).WithTags("Company").WithName("getMyCompany");
        employer.MapPut("/company/me", PutCompanyAsync).WithTags("Company").WithName("putMyCompany");
        employer.MapGet("/employer/vacancies", ListVacanciesAsync).WithTags("Vacancies").WithName("listEmployerVacancies");
        employer.MapPost("/employer/vacancies", CreateVacancyAsync).WithTags("Vacancies").WithName("createVacancy");
        employer.MapPut("/vacancies/{vacancyId:guid}", UpdateVacancyAsync).WithTags("Vacancies").WithName("updateVacancy");
        employer.MapPost("/employer/vacancies/{vacancyId:guid}/publish", PublishVacancyAsync).WithTags("Vacancies").WithName("publishVacancy");
        employer.MapPost("/employer/vacancies/{vacancyId:guid}/close", CloseVacancyAsync).WithTags("Vacancies").WithName("closeVacancy");
        return endpoints;
    }

    private static async Task<IResult> GetPublishedVacancyAsync(
        Guid vacancyId,
        IEmployerService employerService,
        CancellationToken cancellationToken) =>
        (await employerService.GetPublishedVacancyAsync(vacancyId, cancellationToken)).ToHttpResult();

    private static async Task<IResult> GetCompanyAsync(
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        return (await employerService.GetMyCompanyAsync(userId, cancellationToken)).ToHttpResult();
    }

    private static async Task<IResult> PutCompanyAsync(
        UpsertCompanyCommand input,
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        return (await employerService.UpsertMyCompanyAsync(userId, input, cancellationToken)).ToHttpResult();
    }

    private static async Task<IResult> ListVacanciesAsync(
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Ok(Array.Empty<VacancyDetailDto>());
        var vacancies = await employerService.ListMyVacanciesAsync(userId, cancellationToken);
        return Results.Ok(vacancies);
    }

    private static async Task<IResult> CreateVacancyAsync(
        UpsertVacancyCommand input,
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        var result = await employerService.CreateVacancyAsync(userId, input, cancellationToken);
        return result.ToHttpResult(vacancy => $"/api/vacancies/{vacancy.Id}");
    }

    private static async Task<IResult> UpdateVacancyAsync(
        Guid vacancyId,
        UpsertVacancyCommand input,
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        return (await employerService.UpdateVacancyAsync(userId, vacancyId, input, cancellationToken)).ToHttpResult();
    }

    private static async Task<IResult> PublishVacancyAsync(
        Guid vacancyId,
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        return (await employerService.PublishVacancyAsync(userId, vacancyId, cancellationToken)).ToHttpResult();
    }

    private static async Task<IResult> CloseVacancyAsync(
        Guid vacancyId,
        HttpContext context,
        UserManager<ApplicationUser> users,
        IEmployerService employerService,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(context, users, out var userId)) return Results.Unauthorized();
        return (await employerService.CloseVacancyAsync(userId, vacancyId, cancellationToken)).ToHttpResult();
    }

    private static bool TryGetUserId(
        HttpContext context,
        UserManager<ApplicationUser> users,
        out Guid userId) =>
        Guid.TryParse(users.GetUserId(context.User), out userId);
}
