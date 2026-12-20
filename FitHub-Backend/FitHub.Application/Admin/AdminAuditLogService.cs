using System.Globalization;
using System.Text;
using FitHub.Application.Reports;

namespace FitHub.Application.Admin;

public sealed class AdminAuditLogService(IAdminAuditLogRepository repository)
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;
    public const int ExportMaxRows = 5000;

    public async Task<AdminAuditLogResult<AdminAuditLogResponseDto>> GetAuditLogsAsync(
        string? fromDateRaw,
        string? toDateRaw,
        string? action,
        string? actorUserId,
        string? role,
        string? targetType,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (page <= 0)
        {
            return AdminAuditLogResult<AdminAuditLogResponseDto>.Fail("Page must be greater than 0.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            return AdminAuditLogResult<AdminAuditLogResponseDto>.Fail($"Page size must be between 1 and {MaxPageSize}.");
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch is not null && normalizedSearch.Length > MaxSearchLength)
        {
            return AdminAuditLogResult<AdminAuditLogResponseDto>.Fail($"Search text must be at most {MaxSearchLength} characters.");
        }

        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (dateError, fromDate, toDate, fromUtc, toEndExclusiveUtc) =
            ResolveDatesWithDefaultLast30Days(fromDateRaw, toDateRaw, todayEthiopia);

        if (dateError is not null)
        {
            return AdminAuditLogResult<AdminAuditLogResponseDto>.Fail(dateError);
        }

        var query = new AdminAuditLogQuery(
            fromUtc,
            toEndExclusiveUtc,
            Normalize(action),
            Normalize(actorUserId),
            Normalize(role),
            Normalize(targetType),
            normalizedSearch,
            page,
            pageSize);

        var raw = await repository.GetAuditLogsAsync(query, cancellationToken);

        var byAction = raw.ByAction
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Action, StringComparer.OrdinalIgnoreCase)
            .Select(x => new AdminAuditLogActionCountDto(FormatActionLabel(x.Action), x.Count))
            .ToList();

        var items = raw.Items.Select(MapRow).ToList();
        var totalPages = raw.TotalCount == 0 ? 1 : (int)Math.Ceiling(raw.TotalCount / (double)pageSize);

        var dto = new AdminAuditLogResponseDto(
            FromDate: fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TodayEthiopia: todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Page: page,
            PageSize: pageSize,
            TotalCount: raw.TotalCount,
            TotalPages: totalPages,
            Items: items,
            Summary: new AdminAuditLogSummaryDto(
                TotalActions: raw.TotalCount,
                ActiveStaff: raw.ActiveStaff,
                ByAction: byAction),
            Filters: new AdminAuditLogFiltersDto(
                Actions: raw.AvailableActions,
                Staff: raw.AvailableStaff,
                Roles: raw.AvailableRoles,
                TargetTypes: raw.AvailableTargetTypes));

        return AdminAuditLogResult<AdminAuditLogResponseDto>.Success(dto);
    }

    public async Task<AdminAuditLogResult<AdminAuditLogExportResult>> ExportCsvAsync(
        string? fromDateRaw,
        string? toDateRaw,
        string? action,
        string? actorUserId,
        string? role,
        string? targetType,
        string? search,
        CancellationToken cancellationToken)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch is not null && normalizedSearch.Length > MaxSearchLength)
        {
            return AdminAuditLogResult<AdminAuditLogExportResult>.Fail($"Search text must be at most {MaxSearchLength} characters.");
        }

        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (dateError, fromDate, toDate, fromUtc, toEndExclusiveUtc) =
            ResolveDatesWithDefaultLast30Days(fromDateRaw, toDateRaw, todayEthiopia);

        if (dateError is not null)
        {
            return AdminAuditLogResult<AdminAuditLogExportResult>.Fail(dateError);
        }

        var query = new AdminAuditLogQuery(
            fromUtc,
            toEndExclusiveUtc,
            Normalize(action),
            Normalize(actorUserId),
            Normalize(role),
            Normalize(targetType),
            normalizedSearch,
            1,
            ExportMaxRows);

        var (totalCount, rows) = await repository.GetAuditLogsForExportAsync(query, ExportMaxRows, cancellationToken);
        var fromText = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var toText = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var isCapped = totalCount > ExportMaxRows;

        var csv = new CsvExportBuilder();
        csv.AddTitleRow($"Admin Audit Log ({fromText} to {toText})");
        if (isCapped)
        {
            csv.AddTitleRow($"Note: Export capped at {ExportMaxRows} of {totalCount} matching rows.");
        }
        csv.AddBlankRow();

        var mappedRows = rows.Select(MapRow).ToList();
        csv.AddSection(
            "Audit Log",
            ["When (Ethiopia UTC+3)", "Staff", "Role", "Action", "Target Type", "Target ID", "Details"],
            mappedRows.Select(item => (IReadOnlyList<string>)
            [
                item.OccurredAt,
                item.ActorName,
                item.ActorRole,
                item.Action,
                item.TargetType,
                item.TargetId,
                item.Details
            ]));

        return AdminAuditLogResult<AdminAuditLogExportResult>.Success(
            new AdminAuditLogExportResult(fromText, toText, totalCount, isCapped, csv.BuildUtf8WithBom()));
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static (string? Error, DateOnly FromDate, DateOnly ToDate, DateTime FromUtc, DateTime ToEndExclusiveUtc)
        ResolveDatesWithDefaultLast30Days(string? fromDateRaw, string? toDateRaw, DateOnly todayEthiopia)
    {
        var hasFrom = !string.IsNullOrWhiteSpace(fromDateRaw);
        var hasTo = !string.IsNullOrWhiteSpace(toDateRaw);

        if (!hasFrom && !hasTo)
        {
            var defaultFrom = todayEthiopia.AddDays(-29).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var defaultTo = todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var resolved = ReportDateRangeHelper.Resolve(defaultFrom, defaultTo, todayEthiopia);
            return (resolved.Error, resolved.FromDate, resolved.ToDate, resolved.FromUtc, resolved.ToEndExclusiveUtc);
        }

        var result = ReportDateRangeHelper.Resolve(fromDateRaw, toDateRaw, todayEthiopia);
        return (result.Error, result.FromDate, result.ToDate, result.FromUtc, result.ToEndExclusiveUtc);
    }

    private static AdminAuditLogItemDto MapRow(RawAuditLogRow row)
    {
        var occurredEthiopia = row.CreatedAtUtc.AddHours(3).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        var actorName = !string.IsNullOrWhiteSpace(row.ActorNameSnapshot)
            ? row.ActorNameSnapshot.Trim()
            : !string.IsNullOrWhiteSpace(row.ActorFullName)
                ? row.ActorFullName.Trim()
                : !string.IsNullOrWhiteSpace(row.ActorUserName)
                    ? row.ActorUserName.Trim()
                    : "Unknown user";

        var targetId = string.IsNullOrWhiteSpace(row.TargetUserId) ? "-" : row.TargetUserId.Trim();

        string details;
        if (!string.IsNullOrWhiteSpace(row.Details))
        {
            var trimmed = row.Details.Trim();
            details = trimmed.Length <= 500 ? trimmed : trimmed[..500];
        }
        else
        {
            var targetName = string.IsNullOrWhiteSpace(row.TargetUserName) ? null : row.TargetUserName.Trim();
            var targetRole = string.IsNullOrWhiteSpace(row.TargetRole) ? null : row.TargetRole.Trim();

            var parts = new List<string>();
            if (targetName is not null)
            {
                parts.Add(targetName);
            }
            if (targetRole is not null)
            {
                parts.Add($"({targetRole})");
            }
            details = parts.Count > 0 ? string.Join(" ", parts) : "-";
        }

        return new AdminAuditLogItemDto(
            Id: row.Id,
            OccurredAt: occurredEthiopia,
            ActorName: actorName,
            ActorRole: row.ActorRole,
            Action: FormatActionLabel(row.Action),
            TargetType: row.TargetType,
            TargetId: targetId,
            Details: details);
    }

    public static string FormatActionLabel(string action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return "-";
        }

        var text = action.Trim();
        var sb = new StringBuilder(text.Length + 6);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i > 0 && char.IsUpper(c) && !char.IsWhiteSpace(text[i - 1]) && !char.IsUpper(text[i - 1]))
            {
                sb.Append(' ');
                sb.Append(char.ToLowerInvariant(c));
            }
            else if (i == 0)
            {
                sb.Append(char.ToUpperInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
