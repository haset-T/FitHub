using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.DailyPasses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/daily-passes")]
[Authorize(Roles = Roles.Receptionist)]
public class DailyPassesController(DeskDailyPassService service) : ControllerBase
{
    [HttpGet("config")]
    public async Task<ActionResult<DailyPassConfigDto>> GetConfig(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var config = await service.GetConfigAsync(cancellationToken);
        if (config is null)
        {
            return Problem(
                detail: "Daily pass is currently unavailable.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Ok(config);
    }

    [HttpGet("quote")]
    public async Task<ActionResult<DeskDailyPassQuoteDto>> GetQuote(
        [FromQuery] List<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var (quote, error) = await service.GetQuoteAsync(dates, cancellationToken);
        if (error is not null)
        {
            return Problem(detail: error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(quote);
    }

    [HttpGet("customer/{customerRecordId:int}/dates")]
    public async Task<ActionResult<CustomerDailyPassDatesDto>> GetCustomerDates(
        int customerRecordId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await service.GetCustomerDatesAsync(customerRecordId, cancellationToken);
        if (result is null)
        {
            return Problem(
                detail: "Customer record not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<DeskDailyPassSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var summary = await service.GetSummaryAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpGet]
    public async Task<ActionResult<DeskDailyPassListPageDto>> GetPaged(
        [FromQuery] string filter = "today",
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || page > 10000)
        {
            return Problem(
                detail: "Page and pageSize must be at least 1.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        pageSize = Math.Min(pageSize, 50);
        var result = await service.GetPagedAsync(filter, search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<SellDailyPassResponse>> Sell(
        SellDailyPassRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var actorName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? "Receptionist";
        var actor = new AuditActor(userId, actorName, Roles.Receptionist);

        var result = await service.SellAsync(request, userId, actor, cancellationToken);

        return result.Status switch
        {
            DeskDailyPassSaleStatus.CustomerNotFound => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status404NotFound),
            DeskDailyPassSaleStatus.DailyPassUnavailable => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status503ServiceUnavailable),
            DeskDailyPassSaleStatus.DuplicateDailyPass or
            DeskDailyPassSaleStatus.OverlappingMembership => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status409Conflict),
            DeskDailyPassSaleStatus.InvalidDates or
            DeskDailyPassSaleStatus.InvalidPaymentMethod => Problem(
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status400BadRequest),
            _ => StatusCode(StatusCodes.Status201Created, result.Response)
        };
    }
}
