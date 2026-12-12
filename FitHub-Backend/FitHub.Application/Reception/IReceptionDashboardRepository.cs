namespace FitHub.Application.Reception;

public interface IReceptionDashboardRepository
{
    Task<ReceptionDashboardDto> GetDashboardAsync(
        DateTime todayStartUtc,
        DateTime todayEndUtc,
        DateOnly today,
        DateOnly windowEnd,
        CancellationToken cancellationToken);
}
