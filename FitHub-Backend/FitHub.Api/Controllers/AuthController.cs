using System.Net;
using FitHub.Api.Identity;
using FitHub.Application.CustomerRecords;
using FitHub.Application.Email;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.RateLimiting;


namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : ControllerBase
{

    [HttpGet("csrf")]
    public IActionResult Csrf(
    [FromServices] IAntiforgery antiforgery,
    [FromServices] IWebHostEnvironment environment)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);

        // Angular must be able to read this one, so it isn't HttpOnly
        Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment() || Request.IsHttps
        });

        return NoContent();
    }

    [HttpPost("register")]
    public async Task<ActionResult<CurrentUserDto>> Register(
        RegisterRequest request,
        [FromServices] RoleManager<IdentityRole> roleManager,
        [FromServices] ICustomerRecordRepository customerRecordRepository,
        [FromServices] FitHubDbContext dbContext,
        [FromServices] IEmailSender emailSender,
        [FromServices] ILogger<AuthController> logger,
        CancellationToken cancellationToken)
    {
        var normalizedPhone = CustomerRecordService.NormalizeEthiopianPhone(request.Phone);
        if (normalizedPhone is null)
        {
            return Problem(
                detail: "Please enter a valid Ethiopian phone number (e.g., 09XXXXXXXX, 07XXXXXXXX, or +2519XXXXXXXX).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (await customerRecordRepository.PhoneExistsAsync(normalizedPhone, cancellationToken))
        {
            return Problem(
                detail: "A customer record with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var userName = request.UserName.Trim();
        if (userName.Contains('@'))
        {
            return Problem(
                detail: "Username cannot contain '@'.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return Problem(
                detail: "This username is already taken.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return Problem(
                detail: "An account with this email address already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!await roleManager.RoleExistsAsync(Roles.Customer))
        {
            await roleManager.CreateAsync(new IdentityRole(Roles.Customer));
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            if (createResult.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                return Problem(
                    detail: "This username is already taken.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            if (createResult.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
            {
                return Problem(
                    detail: "An account with this email address already exists.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            return Problem(
                detail: string.Join(" ", createResult.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var roleResult = await userManager.AddToRoleAsync(user, Roles.Customer);
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "Could not assign customer role.",
                statusCode: StatusCodes.Status500InternalServerError);
        }

        var fullName = request.FullName.Trim();
        var customer = new CustomerRecord
        {
            FullName = fullName,
            Phone = normalizedPhone,
            Email = email,
            UserId = user.Id
        };

        if (!await customerRecordRepository.AddAsync(customer, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "A customer record with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        await transaction.CommitAsync(cancellationToken);

        try
        {
            var encodedName = WebUtility.HtmlEncode(fullName);
            var htmlBody = $"<p>Hi {encodedName},</p><p>Welcome to FitHubEthiopia! Your account has been created.</p>";
            var textBody = $"Hi {fullName},\n\nWelcome to FitHubEthiopia! Your account has been created.";
            await emailSender.SendAsync(email, "Welcome to FitHubEthiopia", htmlBody, textBody, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send welcome email to {Email}.", email);
        }

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<CurrentUserDto>> Login(LoginRequest request)
    {
        var identifier = request.UserName.Trim();
        var emailUser = await userManager.FindByEmailAsync(identifier);
        var loginUser = emailUser ?? await userManager.FindByNameAsync(identifier);

        if (loginUser is null || !loginUser.IsActive)
        {
            return Problem(
                detail: "We couldn't log you in. Check your details, or try again in a few minutes.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await signInManager.PasswordSignInAsync(
            loginUser.UserName!,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            // The same message for every failure, so we don't reveal which part was wrong
            return Problem(
                detail: "We couldn't log you in. Check your details, or try again in a few minutes.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(await ToDtoAsync(loginUser));
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request,
        [FromServices] IEmailSender emailSender,
        [FromServices] IConfiguration configuration,
        [FromServices] ILogger<AuthController> logger,
        CancellationToken cancellationToken)
    {
        const string genericMessage = "If an account with that email exists, we sent a password reset link.";
        var email = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);

        if (user is not null)
        {
            try
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var baseUrl = (configuration["Frontend:BaseUrl"] ?? "http://localhost:4200").TrimEnd('/');
                var resetUrl = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
                var encodedUrl = WebUtility.HtmlEncode(resetUrl);

                var htmlBody = $"<p>We received a request to reset your FitHubEthiopia password.</p><p><a href=\"{encodedUrl}\">Reset your password</a></p><p>This link expires in 1 hour. If you didn't request this, you can ignore this email.</p>";
                var textBody = $"We received a request to reset your FitHubEthiopia password.\n\nReset your password: {resetUrl}\n\nThis link expires in 1 hour. If you didn't request this, you can ignore this email.";

                await emailSender.SendAsync(email, "Reset your FitHubEthiopia password", htmlBody, textBody, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send password reset email to {Email}.", email);
            }
        }

        return Ok(new { message = genericMessage });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var email = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return Problem(
                detail: "This password reset link is invalid or has expired.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            var isTokenError = result.Errors.Any(e =>
                e.Code.Contains("Token", StringComparison.OrdinalIgnoreCase));

            var detail = isTokenError
                ? "This password reset link is invalid or has expired."
                : string.Join(" ", result.Errors.Select(e => e.Description));

            return Problem(
                detail: detail,
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new { message = "Your password has been reset. You can now log in." });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return Problem(
                detail: string.Join(" ", result.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (user.MustChangePassword)
        {
            user.MustChangePassword = false;
            await userManager.UpdateAsync(user);
        }

        await signInManager.RefreshSignInAsync(user);
        return NoContent();
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();

        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(await ToDtoAsync(user));
    }

    private async Task<CurrentUserDto> ToDtoAsync(ApplicationUser user)
    {
        return new CurrentUserDto(user.UserName!, await userManager.GetRolesAsync(user), user.MustChangePassword);
    }
}