namespace FitHub.Application.Reception;

public class ReceptionDashboardService(IReceptionDashboardRepository repository)
{
    public Task<ReceptionDashboardDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        // Ethiopia is UTC+3
        var ethiopiaNow = DateTime.UtcNow.AddHours(3);
        var today = DateOnly.FromDateTime(ethiopiaNow);
        var todayStartUtc = today.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var windowEnd = today.AddDays(7);

        return repository.GetDashboardAsync(
            todayStartUtc,
            todayEndUtc,
            today,
            windowEnd,
            cancellationToken);
    }
}
