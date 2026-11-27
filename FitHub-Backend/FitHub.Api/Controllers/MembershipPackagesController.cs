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

    [HttpGet("all")]
    public async Task<ActionResult<List<AdminMembershipPackageDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<MembershipPackageDto>> Create(
        CreateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var package = await service.CreateAsync(request, cancellationToken);

        if (package is null)
        {
            return Conflict(new
            {
                message = $"A package named '{request.Name.Trim()}' already exists. Please choose a different name."
            });
        }

        return StatusCode(StatusCodes.Status201Created, package);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<MembershipPackageDto>> Update(
        int id,
        UpdateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(id, request, cancellationToken);

        if (result.Status == UpdatePackageStatus.NotFound)
        {
            return NotFound(new { message = "This package was not found." });
        }

        if (result.Status == UpdatePackageStatus.NameTaken)
        {
            return Conflict(new
            {
                message = $"A package named '{request.Name.Trim()}' already exists. Please choose a different name."
            });
        }

        return Ok(result.Package);
    }

    [HttpPatch("{id:int}/deactivate")]
    public Task<ActionResult<AdminMembershipPackageDto>> Deactivate(
        int id, CancellationToken cancellationToken)
    {
        return SetActive(id, false, cancellationToken);
    }

    [HttpPatch("{id:int}/reactivate")]
    public Task<ActionResult<AdminMembershipPackageDto>> Reactivate(
        int id, CancellationToken cancellationToken)
    {
        return SetActive(id, true, cancellationToken);
    }

    private async Task<ActionResult<AdminMembershipPackageDto>> SetActive(
        int id, bool isActive, CancellationToken cancellationToken)
    {
        var package = await service.SetActiveAsync(id, isActive, cancellationToken);

        if (package is null)
        {
            return NotFound(new { message = "This package was not found." });
        }

        return Ok(package);
    }
}