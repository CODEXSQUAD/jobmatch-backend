using JobMatch.Api.Auth;
using JobMatch.Application.Common;

namespace JobMatch.Api.Common;

internal static class ServiceResultExtensions
{
    public static IResult ToHttpResult<T>(
        this ServiceResult<T> result,
        Func<T, string>? createdLocation = null)
    {
        if (result.IsSuccess)
        {
            return result.IsCreated && createdLocation is not null
                ? Results.Created(createdLocation(result.Value!), result.Value)
                : Results.Ok(result.Value);
        }

        var error = result.Error!;
        var payload = new ApiError(error.Code, error.Message);
        return error.Kind switch
        {
            ServiceErrorKind.Validation => Results.BadRequest(payload),
            ServiceErrorKind.NotFound => Results.NotFound(payload),
            ServiceErrorKind.Conflict => Results.Conflict(payload),
            _ => Results.BadRequest(payload),
        };
    }
}
