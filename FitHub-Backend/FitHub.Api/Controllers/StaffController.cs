using System.Security.Cryptography;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.CustomerRecords;
using FitHub.Persistence;
using FitHub.Persistence.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/staff")]
[Authorize(Roles = Roles.Admin)]
public class StaffController(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    ICustomerRecordRepository customerRecordRepository,
    IAuditLogger auditLogger,
    FitHubDbContext dbContext) : ControllerBase
{
    private static readonly string[] StaffRoles = [Roles.Admin, Roles.Trainer, Roles.Receptionist];

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffDto>>> List(CancellationToken cancellationToken)
    {
        var staffList = new List<StaffDto>();
        var seenUserIds = new HashSet<string>();

        foreach (var role in StaffRoles)
        {
            var usersInRole = await userManager.GetUsersInRoleAsync(role);
            foreach (var user in usersInRole)
            {
                if (!seenUserIds.Add(user.Id))
                {
                    continue;
                }

                staffList.Add(new StaffDto(
                    user.Id,
                    user.UserName ?? string.Empty,
                    user.FullName ?? string.Empty,
                    user.PhoneNumber ?? string.Empty,
                    role,
                    user.IsActive,
                    user.MustChangePassword));
            }
        }

        return Ok(staffList.OrderBy(s => s.FullName).ThenBy(s => s.UserName).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<StaffDto>> Create(
        CreateStaffRequest request,
        CancellationToken cancellationToken)
    {
        var role = request.Role.Trim();
        if (!StaffRoles.Contains(role, StringComparer.Ordinal))
        {
            return Problem(
                detail: "Role must be Admin, Trainer, or Receptionist.",
                statusCode: StatusCodes.Status400BadRequest);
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

        var normalizedPhone = CustomerRecordService.NormalizeEthiopianPhone(request.Phone);
        if (normalizedPhone is null)
        {
            return Problem(
                detail: "Please enter a valid Ethiopian phone number (e.g., 09XXXXXXXX, 07XXXXXXXX, or +2519XXXXXXXX).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var phoneTakenByUser = await dbContext.Users
            .AnyAsync(u => u.PhoneNumber == normalizedPhone, cancellationToken);
        if (phoneTakenByUser || await customerRecordRepository.PhoneExistsAsync(normalizedPhone, cancellationToken))
        {
            return Problem(
                detail: "An account with this phone number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        var fullName = request.FullName.Trim();
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = $"{userName}@staff.fithub.local",
            FullName = fullName,
            PhoneNumber = normalizedPhone,
            IsActive = true,
            MustChangePassword = true
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var createResult = await userManager.CreateAsync(user, request.TemporaryPassword);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: string.Join(" ", createResult.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        var roleResult = await userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Problem(
                detail: "Could not assign staff role.",
                statusCode: StatusCodes.Status500InternalServerError);
        }

        await WriteAuditLogAsync(user.Id, user.UserName!, role, "Create", cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            new StaffDto(user.Id, user.UserName!, fullName, normalizedPhone, role, user.IsActive, user.MustChangePassword));
    }

    [HttpPost("{id}/reset-password")]
    public async Task<ActionResult<ResetStaffPasswordResponse>> ResetPassword(
        string id,
        CancellationToken cancellationToken)
    {
        var currentAdminId = userManager.GetUserId(User);
        if (string.Equals(id, currentAdminId, StringComparison.Ordinal))
        {
            return Problem(
                detail: "You cannot reset your own password through this endpoint. Use change-password instead.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var (target, role) = await FindStaffUserAsync(id);
        if (target is null || role is null)
        {
            return Problem(detail: "Staff account not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var temporaryPassword = GenerateTemporaryPassword();
        var token = await userManager.GeneratePasswordResetTokenAsync(target);
        var resetResult = await userManager.ResetPasswordAsync(target, token, temporaryPassword);
        if (!resetResult.Succeeded)
        {
            return Problem(
                detail: string.Join(" ", resetResult.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        target.MustChangePassword = true;
        await userManager.UpdateAsync(target);
        await userManager.UpdateSecurityStampAsync(target);

        await WriteAuditLogAsync(target.Id, target.UserName ?? string.Empty, role, "ResetPassword", cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(new ResetStaffPasswordResponse(target.Id, target.UserName ?? string.Empty, temporaryPassword));
    }

    [HttpPost("{id}/activate")]
    public async Task<IActionResult> Activate(string id, CancellationToken cancellationToken)
    {
        var (target, role) = await FindStaffUserAsync(id);
        if (target is null || role is null)
        {
            return Problem(detail: "Staff account not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!target.IsActive)
        {
            target.IsActive = true;
            await userManager.UpdateAsync(target);
            await userManager.SetLockoutEndDateAsync(target, null);
            await WriteAuditLogAsync(target.Id, target.UserName ?? string.Empty, role, "Activate", cancellationToken);
        }

        return NoContent();
    }

    [HttpPost("{id}/deactivate")]
    public async Task<IActionResult> Deactivate(string id, CancellationToken cancellationToken)
    {
        var currentAdminId = userManager.GetUserId(User);
        if (string.Equals(id, currentAdminId, StringComparison.Ordinal))
        {
            return Problem(
                detail: "You cannot deactivate your own account.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var (target, role) = await FindStaffUserAsync(id);
        if (target is null || role is null)
        {
            return Problem(detail: "Staff account not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (role == Roles.Admin && target.IsActive && await IsLastActiveAdminAsync(target.Id))
        {
            return Problem(
                detail: "You cannot deactivate the last active Admin account.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (target.IsActive)
        {
            target.IsActive = false;
            await userManager.UpdateAsync(target);
            await userManager.SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue);
            await userManager.UpdateSecurityStampAsync(target);
            await WriteAuditLogAsync(target.Id, target.UserName ?? string.Empty, role, "Deactivate", cancellationToken);
        }

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var currentAdminId = userManager.GetUserId(User);
        if (string.Equals(id, currentAdminId, StringComparison.Ordinal))
        {
            return Problem(
                detail: "You cannot delete your own account.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var (target, role) = await FindStaffUserAsync(id);
        if (target is null || role is null)
        {
            return Problem(detail: "Staff account not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (role == Roles.Admin && target.IsActive && await IsLastActiveAdminAsync(target.Id))
        {
            return Problem(
                detail: "You cannot delete the last active Admin account.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var hasPayments = await dbContext.Payments
            .AnyAsync(p => p.ReceivedByUserId == target.Id, cancellationToken);
        var hasTrainerProfile = await dbContext.TrainerProfiles
            .AnyAsync(t => t.UserId == target.Id, cancellationToken);
        if (hasPayments || hasTrainerProfile)
        {
            return Problem(
                detail: "This staff account has related records and cannot be deleted. Please deactivate it instead.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var targetUserName = target.UserName ?? string.Empty;
        var deleteResult = await userManager.DeleteAsync(target);
        if (!deleteResult.Succeeded)
        {
            return Problem(
                detail: string.Join(" ", deleteResult.Errors.Select(e => e.Description)),
                statusCode: StatusCodes.Status500InternalServerError);
        }

        await WriteAuditLogAsync(id, targetUserName, role, "Delete", cancellationToken);
        return NoContent();
    }

    private async Task<(ApplicationUser? User, string? Role)> FindStaffUserAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return (null, null);
        }

        var roles = await userManager.GetRolesAsync(user);
        var staffRole = roles.FirstOrDefault(r => StaffRoles.Contains(r, StringComparer.Ordinal));
        return staffRole is null ? (null, null) : (user, staffRole);
    }

    private async Task<bool> IsLastActiveAdminAsync(string targetUserId)
    {
        var admins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        return !admins.Any(a => a.IsActive && !string.Equals(a.Id, targetUserId, StringComparison.Ordinal));
    }

    private async Task WriteAuditLogAsync(
        string targetUserId,
        string targetUserName,
        string targetRole,
        string action,
        CancellationToken cancellationToken)
    {
        var adminUserId = userManager.GetUserId(User) ?? string.Empty;
        var adminName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? "Admin";
        var actor = new AuditActor(adminUserId, adminName, Roles.Admin);
        var details = !string.IsNullOrWhiteSpace(targetUserName) && !string.IsNullOrWhiteSpace(targetRole)
            ? $"{targetUserName} ({targetRole})"
            : targetUserName;

        auditLogger.Add(actor, action, "Staff account", targetUserId, targetUserName, targetRole, details);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%&*?";
        const string all = upper + lower + digits + symbols;

        Span<char> chars = stackalloc char[12];
        chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];

        for (var i = 4; i < chars.Length; i++)
        {
            chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }

        RandomNumberGenerator.Shuffle(chars);
        return new string(chars);
    }
}
