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

        var expiringQuery = await context.CustomerMemberships
            .AsNoTracking()
            .Where(m =>
                m.Status != CustomerMembershipStatus.Cancelled &&
                m.StartDate <= today &&
                m.EndDate >= today &&
                m.EndDate <= windowEnd &&
                !renewedCustomerIds.Contains(m.CustomerRecordId))
            .Select(m => new
            {
                m.CustomerRecordId,
                CustomerName = m.CustomerRecord.FullName,
                PackageName = m.MembershipPackage.Name,
                Phone = m.CustomerRecord.Phone,
                m.EndDate
            })
            .ToListAsync(cancellationToken);

        var distinctExpiring = expiringQuery
            .GroupBy(m => m.CustomerRecordId)
            .Select(g => g.OrderBy(m => m.EndDate).First())
            .OrderBy(m => m.EndDate)
            .ThenBy(m => m.CustomerName)
            .ToList();

        var expiringIn7Days = distinctExpiring.Count;
        var expiringSoon = distinctExpiring
            .Take(5)
            .Select(m => new ExpiringMembershipItemDto(
                m.CustomerRecordId,
                m.CustomerName,
                m.PackageName,
                m.Phone,
                m.EndDate,
                m.EndDate.DayNumber - today.DayNumber))
            .ToList();

        return new ReceptionDashboardDto(
            newMembershipsToday,
            moneyReceivedToday,
            expiringIn7Days,
            expiringSoon);
    }
}
