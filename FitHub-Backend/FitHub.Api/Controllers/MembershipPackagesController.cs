using FitHub.Application.MembershipPackages;
using Microsoft.AspNetCore.Mvc;
using FitHub.Api.Identity;
using Microsoft.AspNetCore.Authorization;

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

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("all")]
    public async Task<ActionResult<List<AdminMembershipPackageDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        return Ok(await service.GetAllAsync(cancellationToken));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<MembershipPackageDto>> Create(
        CreateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var package = await service.CreateAsync(request, cancellationToken);

        if (package is null)
        {
            return NameTaken(request.Name);
        }

        return StatusCode(StatusCodes.Status201Created, package);
    }


    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<MembershipPackageDto>> Update(
        int id,
        UpdateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(id, request, cancellationToken);

        if (result.Status == UpdatePackageStatus.NotFound)
        {
            return PackageNotFound();
        }

        if (result.Status == UpdatePackageStatus.NameTaken)
        {
            return NameTaken(request.Name);
        }

        return Ok(result.Package);
    }

    
    [Authorize(Roles = Roles.Admin)]
    [HttpPatch("{id:int}/deactivate")]
    public Task<ActionResult<AdminMembershipPackageDto>> Deactivate(
        int id, CancellationToken cancellationToken)
    {
        return SetActive(id, false, cancellationToken);
    }


    [Authorize(Roles = Roles.Admin)]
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
            return PackageNotFound();
        }

        return Ok(package);
    }

    private ObjectResult PackageNotFound()
    {
        return Problem(
            detail: "This package was not found.",
            statusCode: StatusCodes.Status404NotFound);
    }

    private ObjectResult NameTaken(string name)
    {
        return Problem(
            detail: $"A package named '{name.Trim()}' already exists. Please choose a different name.",
            statusCode: StatusCodes.Status409Conflict);
    }
}