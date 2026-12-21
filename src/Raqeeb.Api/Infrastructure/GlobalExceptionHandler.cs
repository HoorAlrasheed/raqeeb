using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Raqeeb.Api.Infrastructure;

/// <summary>
/// Turns every exception into a consistent problem-details response, so the API never
/// returns an HTML error page or leaks a stack trace.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem = exception switch
        {
            FieldValidationException validation => new ValidationProblemDetails(validation.Errors)
            {
                Status = validation.StatusCode,
                Title = validation.Title
            },
            ApiException api => new ProblemDetails
            {
                Status = api.StatusCode,
                Title = api.Title,
                Detail = api.Message
            },
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "Someone else changed this record at the same time. Reload it and try again."
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Unexpected error",
                Detail = "Something went wrong on our side. The error was logged."
            }
        };

        if (problem.Status >= 500)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        if (exception is QuotaExceededException quota)
        {
            httpContext.Response.Headers.RetryAfter = quota.RetryAfterSeconds.ToString();
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
