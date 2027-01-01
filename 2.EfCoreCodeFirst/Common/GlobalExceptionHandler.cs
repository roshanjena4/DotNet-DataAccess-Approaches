using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace EfCoreCodeFirst.Api.Common;

/// <summary>The single place where exceptions become RFC 9457 ProblemDetails responses.</summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true; // the client has gone, so this is not an error
        }

        var (status, detail) = Map(exception);

        if (status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Detail = detail }
        });
    }

    private static (int Status, string Detail) Map(Exception exception)
    {
        if (exception is AppException app)
            return (app.StatusCode, app.Message);

        // EF Core wraps SqlException in DbUpdateException, Dapper does not. Walking the chain handles both.
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is SqlException sql)
            {
                switch (sql.Number)
                {
                    case 2601 or 2627: return (409, "A record with the same unique value already exists.");
                    case 547: return (409, "The operation conflicts with related data.");
                }
            }
        }

        return (500, "An unexpected error occurred."); // never expose internal details to the client
    }
}
