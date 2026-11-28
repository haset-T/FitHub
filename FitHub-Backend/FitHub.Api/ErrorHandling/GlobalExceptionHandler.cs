using Microsoft.AspNetCore.Diagnostics;

namespace FitHub.Api.ErrorHandling;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Full details go to your log
        logger.LogError(exception, "An unexpected error occurred.");

        // The user gets a safe message
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(
            new { message = "Something went wrong. Please try again later." },
            cancellationToken);

        return true;
    }
}