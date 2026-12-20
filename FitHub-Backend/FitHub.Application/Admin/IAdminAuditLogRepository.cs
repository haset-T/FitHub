namespace FitHub.Application.Admin;

public interface IAdminAuditLogRepository
{
    Task<RawAuditLogPageData> GetAuditLogsAsync(
        AdminAuditLogQuery query,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<RawAuditLogRow> Items)> GetAuditLogsForExportAsync(
        AdminAuditLogQuery query,
        int maxRows,
        CancellationToken cancellationToken);
}
