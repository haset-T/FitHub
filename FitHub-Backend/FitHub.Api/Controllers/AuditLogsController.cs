using FitHub.Api.Identity;
using FitHub.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitHub.Api.Controllers;

[ApiController]
[Route("api/admin/audit-logs")]
public class AuditLogsController(AdminAuditLogService service) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<AdminAuditLogResponseDto>> GetAuditLogs(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        [FromQuery] string? action,
        [FromQuery] string? actorUserId,
        [FromQuery] string? role,
        [FromQuery] string? targetType,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = AdminAuditLogService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.GetAuditLogsAsync(
            fromDate,
            toDate,
            action,
            actorUserId,
            role,
            targetType,
            search,
            page,
            pageSize,
            cancellationToken);

        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpGet("export")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? fromDate,
        [FromQuery] string? toDate,
        [FromQuery] string? action,
        [FromQuery] string? actorUserId,
        [FromQuery] string? role,
        [FromQuery] string? targetType,
        [FromQuery] string? search,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        var result = await service.ExportCsvAsync(
            fromDate,
            toDate,
            action,
            actorUserId,
            role,
            targetType,
            search,
            cancellationToken);

        if (result.Value is null)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest);
        }

        if (result.Value.IsCapped)
        {
            Response.Headers["X-Export-Capped"] = "true";
            Response.Headers["X-Export-Total-Count"] = result.Value.TotalCount.ToString();
        }

        var fileName = $"audit_log_{result.Value.FromDate}_to_{result.Value.ToDate}.csv";
        return File(result.Value.CsvBytes, "text/csv; charset=utf-8", fileName);
    }
}
