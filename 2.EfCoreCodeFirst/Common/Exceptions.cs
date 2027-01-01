namespace EfCoreCodeFirst.Api.Common;

// Services throw these; GlobalExceptionHandler translates them to HTTP status codes.
public abstract class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class BusinessRuleException(string message) : AppException(StatusCodes.Status400BadRequest, message);
public sealed class InvalidCredentialsException(string message) : AppException(StatusCodes.Status401Unauthorized, message);
public sealed class NotFoundException(string message) : AppException(StatusCodes.Status404NotFound, message);
public sealed class ConflictException(string message) : AppException(StatusCodes.Status409Conflict, message);
