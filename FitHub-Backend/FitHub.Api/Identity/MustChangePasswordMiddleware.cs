using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Identity;

namespace FitHub.Api.Identity;

// Blocks authenticated users with MustChangePassword = true from calling anything except password-change, me, logout, and csrf
public class MustChangePasswordMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, UserManager<ApplicationUser> userManager)
    {
        if (context.User.Identity?.IsAuthenticated == true && !IsAllowedEndpoint(context.Request))
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user is not null && user.MustChangePassword)
            {
                await Results.Problem(
                        title: "Password Change Required",
                        detail: "You must change your password before accessing other endpoints.",
                        statusCode: StatusCodes.Status403Forbidden)
                    .ExecuteAsync(context);

                return;
            }
        }

        await next(context);
    }

    private static bool IsAllowedEndpoint(HttpRequest request)
    {
        var path = request.Path.Value?.TrimEnd('/') ?? string.Empty;
        var method = request.Method;

        if (HttpMethods.IsGet(method))
        {
            return path.Equals("/api/auth/csrf", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase);
        }

        if (HttpMethods.IsPost(method))
        {
            return path.Equals("/api/auth/change-password", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/account/password", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase)
                || path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
