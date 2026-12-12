using FitHub.Application.Reception;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class ReceptionDashboardRepository(FitHubDbContext context) : IReceptionDashboardRepository
{
    public async Task<ReceptionDashboardDto> GetDashboardAsync(
        DateTime todayStartUtc,
        DateTime todayEndUtc,
        DateOnly today,
        DateOnly windowEnd,
        CancellationToken cancellationToken)
    {
        var newMembershipsToday = await context.CustomerMemberships
            .CountAsync(
                m => m.CreatedAtUtc != null &&
                     m.CreatedAtUtc >= todayStartUtc &&
                     m.CreatedAtUtc < todayEndUtc,
                cancellationToken);

        var moneyReceivedToday = await context.Payments
            .Where(p => p.PaidAtUtc >= todayStartUtc && p.PaidAtUtc < todayEndUtc)
            .SumAsync(p => (decimal?)p.AmountPaid, cancellationToken) ?? 0m;

        var renewedCustomerIds = context.CustomerMemberships
            .Where(m => m.Status != CustomerMembershipStatus.Cancelled && m.EndDate > windowEnd)
            .Select(m => m.CustomerRecordId);

        var expiringIn7Days = await context.CustomerMemberships
            .Where(m =>
                m.Status != CustomerMembershipStatus.Cancelled &&
                m.StartDate <= today &&
                m.EndDate >= today &&
                m.EndDate <= windowEnd &&
                !renewedCustomerIds.Contains(m.CustomerRecordId))
            .Select(m => m.CustomerRecordId)
            .Distinct()
            .CountAsync(cancellationToken);

        return new ReceptionDashboardDto(
            newMembershipsToday,
            moneyReceivedToday,
            expiringIn7Days);
    }
}
