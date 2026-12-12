using FitHub.Api.Identity;
using FitHub.Application.Reception;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/reception")]
public class ReceptionController(ReceptionDashboardService service) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("dashboard")]
    public async Task<ActionResult<ReceptionDashboardDto>> GetDashboard(CancellationToken cancellationToken)
    {
        var dashboard = await service.GetDashboardAsync(cancellationToken);
        return Ok(dashboard);
    }
}
