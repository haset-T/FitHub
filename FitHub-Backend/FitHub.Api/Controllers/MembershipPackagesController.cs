using FitHub.Application.MembershipPackages;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/membership-packages")]
public class MembershipPackagesController(MembershipPackageService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<MembershipPackageDto>>> GetActive(CancellationToken cancellationToken)
    {
        return Ok(await service.GetActiveAsync(cancellationToken));
    }
}