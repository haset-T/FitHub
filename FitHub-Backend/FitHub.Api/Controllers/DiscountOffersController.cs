using FitHub.Application.DiscountOffers;
using FitHub.Api.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/discount-offers")]
public class DiscountOffersController(DiscountOfferService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("active")]
    public async Task<ActionResult<List<ActivePackageDiscountDto>>> GetActive(
        CancellationToken cancellationToken)
    {
        return Ok(await service.GetActivePublicAsync(cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<List<DiscountOfferAdminDto>>> GetAll(
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var result = await service.GetAllAsync(status, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: result.StatusCode);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DiscountOfferAdminDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetByIdAsync(id, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: result.StatusCode);
        }

        return Ok(result.Value);
    }

    [HttpPost]
    public async Task<ActionResult<DiscountOfferDto>> Create(
        CreateDiscountOfferRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(request, cancellationToken);

        if (result.Offer is null)
        {
            var statusCode = result.IsConflict
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;

            return Problem(detail: result.Error, statusCode: statusCode);
        }

        return StatusCode(StatusCodes.Status201Created, result.Offer);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DiscountOfferAdminDto>> Update(
        int id,
        UpdateDiscountOfferRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.UpdateAsync(id, request, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: result.StatusCode);
        }

        return Ok(result.Value);
    }

    [HttpPatch("{id:int}/end")]
    public async Task<ActionResult<DiscountOfferAdminDto>> End(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await service.EndAsync(id, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: result.StatusCode);
        }

        return Ok(result.Value);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await service.DeleteAsync(id, cancellationToken);
        if (!result.Value)
        {
            return Problem(detail: result.Error, statusCode: result.StatusCode);
        }

        return NoContent();
    }
}
