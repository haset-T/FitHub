namespace FitHub.Application.Admin;

public interface IAdminDashboardRepository
{
    Task<AdminDashboardDto> GetDashboardAsync(
        DateOnly today,
        DateOnly monthStart,
        DateOnly monthEnd,
        DateTime monthStartUtc,
        DateTime monthEndUtc,
        DateOnly windowEnd,
        CancellationToken cancellationToken);
}
