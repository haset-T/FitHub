using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Services;

public class MembershipStatusSyncService(
    IServiceScopeFactory scopeFactory,
    ILogger<MembershipStatusSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await SyncStatusesAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SyncStatusesAsync(stoppingToken);
        }
    }

    private async Task SyncStatusesAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<FitHubDbContext>();

            // Ethiopia is UTC+3
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

            await context.CustomerMemberships
                .Where(m =>
                    m.Status == CustomerMembershipStatus.Scheduled &&
                    m.StartDate <= today &&
                    m.EndDate >= today)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(m => m.Status, CustomerMembershipStatus.Active),
                    cancellationToken);

            await context.CustomerMemberships
                .Where(m =>
                    (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                    m.EndDate < today)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(m => m.Status, CustomerMembershipStatus.Expired),
                    cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error syncing customer membership statuses.");
        }
    }
}
