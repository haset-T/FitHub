using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.CustomerMemberships;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController(CustomerMembershipService service) : ControllerBase
{
    [Authorize(Roles = Roles.Customer)]
    [HttpGet("me/memberships")]
    public async Task<ActionResult<IReadOnlyList<MyMembershipDto>>> GetMyMemberships(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var memberships = await service.GetMyMembershipsAsync(userId, cancellationToken);
        return Ok(memberships);
    }
}
