namespace FitHub.Application.Admin;

public sealed record AdminAuditLogItemDto(
    int Id,
    string OccurredAt,
    string ActorName,
    string ActorRole,
    string Action,
    string TargetType,
    string TargetId,
    string Details);

public sealed record AdminAuditLogActorOptionDto(
    string Id,
    string Name,
    string Role);

public sealed record AdminAuditLogActionCountDto(
    string Action,
    int Count);

public sealed record AdminAuditLogSummaryDto(
    int TotalActions,
    int ActiveStaff,
    IReadOnlyList<AdminAuditLogActionCountDto> ByAction);

public sealed record AdminAuditLogFiltersDto(
    IReadOnlyList<string> Actions,
    IReadOnlyList<AdminAuditLogActorOptionDto> Staff,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> TargetTypes);

public sealed record AdminAuditLogResponseDto(
    string FromDate,
    string ToDate,
    string TodayEthiopia,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<AdminAuditLogItemDto> Items,
    AdminAuditLogSummaryDto Summary,
    AdminAuditLogFiltersDto Filters);

public sealed record AdminAuditLogExportResult(
    string FromDate,
    string ToDate,
    int TotalCount,
    bool IsCapped,
    byte[] CsvBytes);

public sealed record AdminAuditLogQuery(
    DateTime FromUtc,
    DateTime ToEndExclusiveUtc,
    string? Action,
    string? ActorUserId,
    string? ActorRole,
    string? TargetType,
    string? Search,
    int Page,
    int PageSize);

public sealed record RawAuditLogRow(
    int Id,
    DateTime CreatedAtUtc,
    string AdminUserId,
    string? ActorNameSnapshot,
    string ActorFullName,
    string ActorUserName,
    string ActorRole,
    string Action,
    string TargetType,
    string TargetUserId,
    string TargetUserName,
    string TargetRole,
    string? Details);

public sealed record RawAuditActionCount(
    string Action,
    int Count);

public sealed record RawAuditLogPageData(
    int TotalCount,
    int ActiveStaff,
    IReadOnlyList<RawAuditActionCount> ByAction,
    IReadOnlyList<RawAuditLogRow> Items,
    IReadOnlyList<string> AvailableActions,
    IReadOnlyList<AdminAuditLogActorOptionDto> AvailableStaff,
    IReadOnlyList<string> AvailableRoles,
    IReadOnlyList<string> AvailableTargetTypes);

public sealed record AdminAuditLogResult<T>(T? Value, string? Error)
{
    public static AdminAuditLogResult<T> Success(T value) => new(value, null);
    public static AdminAuditLogResult<T> Fail(string error) => new(default, error);
}
