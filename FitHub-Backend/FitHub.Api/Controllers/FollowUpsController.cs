using FitHub.Api.Identity;
using FitHub.Application.Reception;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/reception/follow-ups")]
[Authorize(Roles = Roles.Receptionist)]
public class FollowUpsController(FollowUpsService service) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<FollowUpSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await service.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpGet]
    public async Task<ActionResult<FollowUpListPageDto>> GetPaged(
        [FromQuery] string? tab = "expiringSoon",
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.GetPagedAsync(tab, search, page, pageSize, cancellationToken);
        return Ok(result);
    }
}
