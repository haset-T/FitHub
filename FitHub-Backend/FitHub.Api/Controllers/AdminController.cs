using FitHub.Api.Identity;
using FitHub.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController(
    AdminDashboardService service,
    AdminCustomersService customersService) : ControllerBase
{
    private static readonly string[] AllowedStatuses = ["all", "active", "scheduled", "ended", "none"];

    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken cancellationToken)
    {
        var dashboard = await service.GetDashboardAsync(cancellationToken);
        return Ok(dashboard);
    }

    [HttpGet("customers")]
    public async Task<ActionResult<AdminCustomerListResponseDto>> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] string status = "all",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = status.Trim().ToLowerInvariant();
        if (!AllowedStatuses.Contains(normalizedStatus, StringComparer.Ordinal))
        {
            return Problem(
                detail: "Status must be one of: all, active, scheduled, ended, none.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (page <= 0)
        {
            return Problem(
                detail: "Page must be greater than 0.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return Problem(
                detail: "Page size must be between 1 and 100.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await customersService.GetCustomersAsync(
            search,
            normalizedStatus,
            page,
            pageSize,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("customers/{id:int}")]
    public async Task<ActionResult<AdminCustomerDetailsDto>> GetCustomerDetails(
        int id,
        CancellationToken cancellationToken)
    {
        var details = await customersService.GetCustomerDetailsAsync(id, cancellationToken);
        if (details is null)
        {
            return Problem(
                detail: "Customer not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(details);
    }
}
