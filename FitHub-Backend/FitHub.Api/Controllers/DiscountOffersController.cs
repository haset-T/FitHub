using FitHub.Application.DiscountOffers;
using Microsoft.AspNetCore.Mvc;
using FitHub.Api.Identity;
using Microsoft.AspNetCore.Authorization;

namespace FitHub.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/discount-offers")]
public class DiscountOffersController(DiscountOfferService service) : ControllerBase
{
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
}