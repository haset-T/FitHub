namespace FitHub.Application.Admin;

public class AdminDashboardService(IAdminDashboardRepository repository)
{
    public Task<AdminDashboardDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        // Ethiopia is UTC+3
        var ethiopiaNow = DateTime.UtcNow.AddHours(3);
        var today = DateOnly.FromDateTime(ethiopiaNow);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        var monthStartUtc = monthStart.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var monthEndUtc = monthEnd.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var windowEnd = today.AddDays(7);

        return repository.GetDashboardAsync(
            today,
            monthStart,
            monthEnd,
            monthStartUtc,
            monthEndUtc,
            windowEnd,
            cancellationToken);
    }
}
