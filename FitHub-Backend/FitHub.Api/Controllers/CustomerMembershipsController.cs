using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.CustomerMemberships;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/customer-memberships")]
public class CustomerMembershipsController(CustomerMembershipService service) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost]
    public async Task<ActionResult<CustomerMembershipDto>> Assign(
        AssignMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var receivedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(receivedByUserId))
        {
            return Unauthorized();
        }

        var actorName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? "Receptionist";
        var actor = new AuditActor(receivedByUserId, actorName, Roles.Receptionist);

        var result = await service.AssignAsync(request, receivedByUserId, cancellationToken, actor);

        return result.Status switch
        {
            AssignMembershipStatus.CustomerNotFound => Problem(
                detail: "Customer record not found.",
                statusCode: StatusCodes.Status404NotFound),
            AssignMembershipStatus.PackageNotFound => Problem(
                detail: "Membership package not found.",
                statusCode: StatusCodes.Status404NotFound),
            AssignMembershipStatus.PackageInactive => Problem(
                detail: "Membership package is not active.",
                statusCode: StatusCodes.Status400BadRequest),
            AssignMembershipStatus.OverlappingMembership => Problem(
                detail: "Customer already has an active or overlapping membership.",
                statusCode: StatusCodes.Status409Conflict),
            AssignMembershipStatus.StartDateInPast => Problem(
                detail: "Start date cannot be in the past.",
                statusCode: StatusCodes.Status400BadRequest),
            _ => StatusCode(StatusCodes.Status201Created, result.Membership)
        };
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("quote")]
    public async Task<ActionResult<MembershipQuoteDto>> GetQuote(
        [FromQuery] int customerRecordId,
        [FromQuery] int membershipPackageId,
        [FromQuery] DateOnly? startDate = null,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetQuoteAsync(
            customerRecordId,
            membershipPackageId,
            startDate,
            cancellationToken);

        return result.Status switch
        {
            QuoteMembershipStatus.CustomerNotFound => Problem(
                detail: "Customer record not found.",
                statusCode: StatusCodes.Status404NotFound),
            QuoteMembershipStatus.PackageNotFound => Problem(
                detail: "Membership package not found.",
                statusCode: StatusCodes.Status404NotFound),
            QuoteMembershipStatus.PackageInactive => Problem(
                detail: "Membership package is not active.",
                statusCode: StatusCodes.Status400BadRequest),
            QuoteMembershipStatus.StartDateInPast => Problem(
                detail: "Start date cannot be in the past.",
                statusCode: StatusCodes.Status400BadRequest),
            _ => Ok(result.Quote)
        };
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("recent")]
    public async Task<ActionResult<IReadOnlyList<RecentMembershipDto>>> GetRecent(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || page > 10000)
        {
            return Problem(
                detail: "Page and pageSize must be at least 1.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        pageSize = Math.Min(pageSize, 50);

        var memberships = await service.GetRecentAsync(page, pageSize, cancellationToken);
        return Ok(memberships);
    }
}