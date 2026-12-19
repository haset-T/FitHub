using FitHub.Api.Identity;
using FitHub.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService service) : ControllerBase
{
    [HttpGet("revenue")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<RevenueReportDto>> GetRevenue(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        [FromQuery] string? groupBy,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetRevenueReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpGet("revenue/export")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ExportRevenueCsv(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetRevenueReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        var bytes = service.BuildRevenueCsv(result.Value);
        var fileName = $"revenue_{result.Value.FromDate}_to_{result.Value.ToDate}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    [HttpGet("membership")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MembershipReportDto>> GetMembership(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetMembershipReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpGet("membership/export")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ExportMembershipCsv(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetMembershipReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        var bytes = service.BuildMembershipCsv(result.Value);
        var fileName = $"membership_{result.Value.FromDate}_to_{result.Value.ToDate}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    [HttpGet("dailypass")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DailyPassReportDto>> GetDailyPass(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetDailyPassReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpGet("dailypass/export")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ExportDailyPassCsv(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetDailyPassReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        var bytes = service.BuildDailyPassCsv(result.Value);
        var fileName = $"dailypass_{result.Value.FromDate}_to_{result.Value.ToDate}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    [HttpGet("discounts")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DiscountReportDto>> GetDiscounts(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetDiscountReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpGet("discounts/export")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ExportDiscountsCsv(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetDiscountReportAsync(fromDate, toDate, cancellationToken);
        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        var bytes = service.BuildDiscountCsv(result.Value);
        var fileName = $"discounts_{result.Value.FromDate}_to_{result.Value.ToDate}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}
