namespace Raqeeb.Api.Infrastructure;

/// <summary>
/// An expected failure with a known HTTP status. Services throw these; the global
/// exception handler turns them into RFC 9457 problem details.
/// </summary>
public abstract class ApiException(int statusCode, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;

    public string Title { get; } = title;
}

public sealed class NotFoundException(string detail)
    : ApiException(StatusCodes.Status404NotFound, "Not found", detail);

public sealed class ForbiddenException(string detail)
    : ApiException(StatusCodes.Status403Forbidden, "Forbidden", detail);

public sealed class UnauthorizedException(string detail)
    : ApiException(StatusCodes.Status401Unauthorized, "Unauthorized", detail);

/// <summary>The request is valid, but the resource is not in a state that allows it.</summary>
public sealed class ConflictException(string detail)
    : ApiException(StatusCodes.Status409Conflict, "Conflict", detail);

public sealed class LockedException(string detail)
    : ApiException(StatusCodes.Status423Locked, "Locked", detail);

public sealed class QuotaExceededException(string detail, int retryAfterSeconds)
    : ApiException(StatusCodes.Status429TooManyRequests, "Daily limit reached", detail)
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

/// <summary>A field-level validation failure that data annotations alone can't express.</summary>
public sealed class FieldValidationException(string field, string message)
    : ApiException(StatusCodes.Status400BadRequest, "One or more validation errors occurred.", message)
{
    public IDictionary<string, string[]> Errors { get; } = new Dictionary<string, string[]> { [field] = [message] };

    public FieldValidationException(IDictionary<string, string[]> errors)
        : this(errors.Keys.First(), errors.Values.First().First())
    {
        Errors = errors;
    }
}
