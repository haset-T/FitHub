using FitHub.Application.DailyPasses;
using Microsoft.AspNetCore.Mvc;
using FitHub.Api.Identity;
using Microsoft.AspNetCore.Authorization;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/daily-price")]
public class DailyPriceController(DailyPassSettingService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DailyPriceDto>> Get(CancellationToken cancellationToken)
    {
        var price = await service.GetAsync(cancellationToken);

        if (price is null)
        {
            return Problem(
                detail: "The daily pass isn't available yet.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(price);
    }


    [Authorize(Roles = Roles.Admin)]
    [HttpPut]
    public async Task<ActionResult<DailyPriceDto>> Set(
        SetDailyPriceRequest request,
        CancellationToken cancellationToken)
    {
        var price = await service.SetAsync(request, cancellationToken);

        if (price is null)
        {
            return Problem(
                detail: "The price can have at most 2 decimal places.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(price);
    }
}