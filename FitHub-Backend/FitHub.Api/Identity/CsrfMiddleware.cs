using Microsoft.AspNetCore.Antiforgery;

namespace FitHub.Api.Identity;

// Checks the CSRF token on every request that can change something
public class CsrfMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        var method = context.Request.Method;

        var isReadOnly = HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method);

        if (!isReadOnly)
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                await Results.Problem(
                        detail: "Your security check failed. Please refresh the page and try again.",
                        statusCode: StatusCodes.Status400BadRequest)
                    .ExecuteAsync(context);

                return;
            }
        }

        await next(context);
    }
}