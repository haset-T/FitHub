using FitHub.Application.Reception;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public sealed class FollowUpsRepository(FitHubDbContext context) : IFollowUpsRepository
{
    public async Task<FollowUpSummaryDto> GetSummaryAsync(
        DateOnly today,
        int expiringSoonDays,
        int expiredDays,
        CancellationToken cancellationToken)
    {
        var soonEnd = today.AddDays(expiringSoonDays);
        var expiredStart = today.AddDays(-expiredDays);

        var latest = GetLatestNonCancelledMemberships();

        var expiringSoonCount = await latest
            .Where(m => m.EndDate >= today && m.EndDate <= soonEnd && m.Status != CustomerMembershipStatus.Scheduled && m.StartDate <= today)
            .CountAsync(cancellationToken);

        var recentlyExpiredCount = await latest
            .Where(m => m.EndDate < today && m.EndDate >= expiredStart)
            .CountAsync(cancellationToken);

        return new FollowUpSummaryDto(
            expiringSoonCount,
            recentlyExpiredCount,
            expiringSoonDays,
            expiredDays,
            today);
    }

    public async Task<FollowUpListPageDto> GetPagedAsync(
        string tab,
        string? search,
        DateOnly today,
        int expiringSoonDays,
        int expiredDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var summary = await GetSummaryAsync(today, expiringSoonDays, expiredDays, cancellationToken);
        var soonEnd = today.AddDays(expiringSoonDays);
        var expiredStart = today.AddDays(-expiredDays);

        var query = GetLatestNonCancelledMemberships();

        var isExpiredTab = tab == "recentlyExpired";
        query = isExpiredTab
            ? query.Where(m => m.EndDate < today && m.EndDate >= expiredStart)
            : query.Where(m => m.EndDate >= today && m.EndDate <= soonEnd && m.Status != CustomerMembershipStatus.Scheduled && m.StartDate <= today);

        var trimmed = search?.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            var term = trimmed.ToLower();
            query = query.Where(m =>
                m.CustomerRecord.FullName.ToLower().Contains(term) ||
                m.CustomerRecord.Phone.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        query = isExpiredTab
            ? query.OrderByDescending(m => m.EndDate).ThenBy(m => m.CustomerRecordId)
            : query.OrderBy(m => m.EndDate).ThenBy(m => m.CustomerRecordId);

        var rawItems = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new
            {
                m.CustomerRecordId,
                m.CustomerRecord.FullName,
                m.CustomerRecord.Phone,
                m.CustomerRecord.Email,
                HasAccount = m.CustomerRecord.UserId != null,
                PackageName = m.MembershipPackage.Name,
                m.EndDate
            })
            .ToListAsync(cancellationToken);

        var items = rawItems
            .Select(x => new FollowUpItemDto(
                x.CustomerRecordId,
                x.FullName,
                x.Phone,
                x.Email,
                x.HasAccount,
                x.PackageName,
                x.EndDate,
                isExpiredTab ? (today.DayNumber - x.EndDate.DayNumber) : (x.EndDate.DayNumber - today.DayNumber),
                isExpiredTab ? "Expired" : "Active"))
            .ToList();

        return new FollowUpListPageDto(
            items,
            totalCount,
            page,
            pageSize,
            tab,
            expiringSoonDays,
            expiredDays,
            summary.ExpiringSoonCount,
            summary.RecentlyExpiredCount,
            today);
    }

    private IQueryable<CustomerMembership> GetLatestNonCancelledMemberships()
    {
        return context.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.Status != CustomerMembershipStatus.Cancelled)
            .Where(m => !context.CustomerMemberships.Any(other =>
                other.CustomerRecordId == m.CustomerRecordId &&
                other.Status != CustomerMembershipStatus.Cancelled &&
                (other.EndDate > m.EndDate || (other.EndDate == m.EndDate && other.Id > m.Id))));
    }
}
