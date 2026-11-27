using FitHub.Application.DailyPasses;
using Microsoft.AspNetCore.Mvc;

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
            return NotFound(new { message = "The daily pass isn't available yet." });
        }

        return Ok(price);
    }

    [HttpPut]
    public async Task<ActionResult<DailyPriceDto>> Set(
        SetDailyPriceRequest request,
        CancellationToken cancellationToken)
    {
        var price = await service.SetAsync(request, cancellationToken);

        if (price is null)
        {
            return BadRequest(new { message = "The price can have at most 2 decimal places." });
        }

        return Ok(price);
    }
}