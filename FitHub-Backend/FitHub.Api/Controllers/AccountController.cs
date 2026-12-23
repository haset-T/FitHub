using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

public sealed record AccountProfileDto(
    string Id,
    string FullName,
    string UserName,
    string Email,
    string Role);

public sealed record UpdateAccountProfileRequest(string? FullName);

public sealed record ChangeAccountPasswordRequest(
    string? CurrentPassword,
    string? NewPassword,
    string? ConfirmPassword);

[ApiController]
[Route("api/account")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Receptionist},{Roles.Trainer}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FitHubDbContext dbContext,
    IAuditLogger auditLogger) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<AccountProfileDto>> Me(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var readUser = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == user.Id)
            .OrderBy(u => u.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (readUser is null)
        {
            return Unauthorized();
        }

        var roles = await userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? string.Empty;

        return Ok(new AccountProfileDto(
            readUser.Id,
            readUser.FullName ?? string.Empty,
            readUser.UserName ?? string.Empty,
            readUser.Email ?? string.Empty,
            role));
    }

    [HttpPut("profile")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Receptionist}")]
    public async Task<ActionResult<AccountProfileDto>> UpdateProfile(
        UpdateAccountProfileRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = (request.FullName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(fullName))
        {
            return ValidationError(new Dictionary<string, string>
            {
                ["fullName"] = "Full name is required."
            });
        }

        if (fullName.Length > 100)
        {
            return ValidationError(new Dictionary<string, string>
            {
                ["fullName"] = "Full name must be at most 100 characters."
            });
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var roles = await userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? string.Empty;
        var oldName = (user.FullName ?? string.Empty).Trim();

        if (!string.Equals(oldName, fullName, StringComparison.Ordinal))
        {
            var strategy = dbContext.Database.CreateExecutionStrategy();
            var saved = await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    user.FullName = fullName;
                    var updateResult = await userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return false;
                    }

                    var actor = new AuditActor(user.Id, fullName, role);
                    auditLogger.Add(
                        actor,
                        action: "UpdateProfile",
                        targetType: "Staff account",
                        targetId: user.Id,
                        targetLabel: fullName,
                        targetRole: role,
                        details: $"{(string.IsNullOrEmpty(oldName) ? "(empty)" : oldName)} to {fullName}");

                    await dbContext.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);
                    return true;
                }
                catch
                {
                    await tx.RollbackAsync(cancellationToken);
                    return false;
                }
            });

            if (!saved)
            {
                return Problem(
                    detail: "We couldn't update your name right now. Please try again.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        return Ok(new AccountProfileDto(
            user.Id,
            user.FullName ?? string.Empty,
            user.UserName ?? string.Empty,
            user.Email ?? string.Empty,
            role));
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(
        ChangeAccountPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var currentPassword = request.CurrentPassword ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;
        var confirmPassword = request.ConfirmPassword ?? string.Empty;

        // (a) Required fields and confirm match
        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(currentPassword))
        {
            fieldErrors["currentPassword"] = "Current password is required.";
        }
        if (string.IsNullOrEmpty(newPassword))
        {
            fieldErrors["newPassword"] = "New password is required.";
        }
        if (string.IsNullOrEmpty(confirmPassword))
        {
            fieldErrors["confirmPassword"] = "Please confirm your new password.";
        }
        else if (!string.IsNullOrEmpty(newPassword) && newPassword != confirmPassword)
        {
            fieldErrors["confirmPassword"] = "Passwords do not match.";
        }

        if (fieldErrors.Count > 0)
        {
            return ValidationError(fieldErrors);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        // (b) Lockout check
        if (await userManager.IsLockedOutAsync(user))
        {
            return Problem(
                detail: "Too many failed attempts. Please try again in a few minutes.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        // (c) Verify current password (triggers lockout on failure)
        var check = await signInManager.CheckPasswordSignInAsync(
            user,
            currentPassword,
            lockoutOnFailure: true);

        if (!check.Succeeded)
        {
            if (check.IsLockedOut)
            {
                return Problem(
                    detail: "Too many failed attempts. Please try again in a few minutes.",
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            return ValidationError(new Dictionary<string, string>
            {
                ["currentPassword"] = "Current password is incorrect."
            });
        }

        // (d) New password must differ from current password
        if (string.Equals(newPassword, currentPassword, StringComparison.Ordinal))
        {
            return ValidationError(new Dictionary<string, string>
            {
                ["newPassword"] = "New password must be different from your current password."
            });
        }

        // (e) + (f) Change password, clear MustChangePassword, and write audit row in ONE transaction
        var roles = await userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? string.Empty;
        var actorName = !string.IsNullOrWhiteSpace(user.FullName)
            ? user.FullName
            : user.UserName ?? user.Email ?? "Staff";

        IdentityResult? changeResult = null;
        var strategy = dbContext.Database.CreateExecutionStrategy();
        var committed = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                changeResult = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
                if (!changeResult.Succeeded)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return false;
                }

                if (user.MustChangePassword)
                {
                    user.MustChangePassword = false;
                    var flagResult = await userManager.UpdateAsync(user);
                    if (!flagResult.Succeeded)
                    {
                        await tx.RollbackAsync(cancellationToken);
                        return false;
                    }
                }

                var actor = new AuditActor(user.Id, actorName, role);
                auditLogger.Add(
                    actor,
                    action: "ChangePassword",
                    targetType: "Staff account",
                    targetId: user.Id,
                    targetLabel: actorName,
                    targetRole: role,
                    details: "Own password changed");

                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return true;
            }
            catch
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }
        });

        if (changeResult is not null && !changeResult.Succeeded)
        {
            return ValidationError(MapPasswordErrors(changeResult.Errors));
        }

        if (!committed)
        {
            return Problem(
                detail: "We couldn't change your password right now. Your password was not changed.",
                statusCode: StatusCodes.Status500InternalServerError);
        }

        // Keep this device signed in with the new security stamp; other devices are invalidated
        await signInManager.RefreshSignInAsync(user);
        return Ok(new { message = "Your password has been changed." });
    }

    private BadRequestObjectResult ValidationError(IReadOnlyDictionary<string, string> fieldErrors) =>
        BadRequest(new
        {
            title = "Validation failed",
            detail = "Please fix the highlighted errors.",
            status = StatusCodes.Status400BadRequest,
            errors = fieldErrors
        });

    private static Dictionary<string, string> MapPasswordErrors(IEnumerable<IdentityError> errors)
    {
        var messages = new List<string>();
        foreach (var err in errors)
        {
            var mapped = err.Code switch
            {
                "PasswordTooShort" => "Password must be at least 8 characters.",
                "PasswordRequiresUpper" => "Password needs an uppercase letter.",
                "PasswordRequiresLower" => "Password needs a lowercase letter.",
                "PasswordRequiresDigit" => "Password needs a number.",
                "PasswordRequiresNonAlphanumeric" => "Password needs a symbol.",
                "PasswordRequiresUniqueChars" => "Password needs more unique characters.",
                _ => "Password does not meet the requirements."
            };
            if (!messages.Contains(mapped))
            {
                messages.Add(mapped);
            }
        }

        return new Dictionary<string, string>
        {
            ["newPassword"] = messages.Count > 0
                ? string.Join(" ", messages)
                : "Password does not meet the requirements."
        };
    }
}
