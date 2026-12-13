namespace JobMatch.Application.Common;

public enum ServiceErrorKind
{
    Validation,
    NotFound,
    Conflict,
}

public sealed record ServiceError(ServiceErrorKind Kind, string Code, string Message);

public sealed record ServiceResult<T>(T? Value, ServiceError? Error, bool IsCreated = false)
{
    public bool IsSuccess => Error is null;

    public static ServiceResult<T> Ok(T value) => new(value, null, IsCreated: false);

    public static ServiceResult<T> Created(T value) => new(value, null, IsCreated: true);

    public static ServiceResult<T> Validation(string code, string message) =>
        new(default, new ServiceError(ServiceErrorKind.Validation, code, message));

    public static ServiceResult<T> NotFound(string code, string message) =>
        new(default, new ServiceError(ServiceErrorKind.NotFound, code, message));

    public static ServiceResult<T> Conflict(string code, string message) =>
        new(default, new ServiceError(ServiceErrorKind.Conflict, code, message));
}
