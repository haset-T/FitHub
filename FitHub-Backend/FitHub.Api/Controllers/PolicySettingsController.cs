using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.PolicySettings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using FitHub.Persistence.Identity;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/admin/settings")]
[Authorize(Roles = Roles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PolicySettingsController(
    PolicySettingService service,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PolicySettingsResponseDto>> GetAll(CancellationToken cancellationToken)
    {
        var response = await service.GetAllAsync(cancellationToken);
        return Ok(response);
    }

    [HttpPut]
    public async Task<ActionResult<PolicySettingsResponseDto>> Update(
        UpdatePolicySettingsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var user = string.IsNullOrEmpty(userId) ? null : await userManager.FindByIdAsync(userId);
        var actorName = !string.IsNullOrWhiteSpace(user?.FullName)
            ? user.FullName
            : user?.Email ?? User.Identity?.Name ?? "Admin";

        var actor = new AuditActor(userId, actorName, Roles.Admin);
        var result = await service.UpdateAsync(request, actor, cancellationToken);

        if (!result.Succeeded)
        {
            if (result.FieldErrors is { Count: > 0 })
            {
                return BadRequest(new
                {
                    title = "Validation failed",
                    detail = result.ErrorMessage,
                    status = StatusCodes.Status400BadRequest,
                    errors = result.FieldErrors
                });
            }

            return Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Response);
    }
}
