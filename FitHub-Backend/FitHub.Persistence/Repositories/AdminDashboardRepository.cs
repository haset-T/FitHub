using FitHub.Application.Admin;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class AdminDashboardRepository(FitHubDbContext context) : IAdminDashboardRepository
{
    private static readonly string[] StaffRoleNames = ["Admin", "Trainer", "Receptionist"];

    public async Task<AdminDashboardDto> GetDashboardAsync(
        DateOnly today,
        DateOnly monthStart,
        DateOnly monthEnd,
        DateTime monthStartUtc,
        DateTime monthEndUtc,
        DateOnly windowEnd,
        CancellationToken cancellationToken)
    {
        var activeMembers = await context.CustomerMemberships
            .Where(m =>
                m.Status == CustomerMembershipStatus.Active &&
                m.StartDate <= today &&
                m.EndDate >= today)
            .Select(m => m.CustomerRecordId)
            .Distinct()
            .CountAsync(cancellationToken);

        var newMembersThisMonth = await context.CustomerMemberships
            .Where(m => m.Status != CustomerMembershipStatus.Cancelled)
            .GroupBy(m => m.CustomerRecordId)
            .Select(g => g.Min(m => m.StartDate))
            .CountAsync(
                firstStart => firstStart >= monthStart && firstStart < monthEnd,
                cancellationToken);

        var expiringIn7Days = await context.CustomerMemberships
            .CountAsync(
                m => m.Status != CustomerMembershipStatus.Cancelled &&
                     m.StartDate <= today &&
                     m.EndDate >= today &&
                     m.EndDate <= windowEnd,
                cancellationToken);

        var activeTrainers = await context.TrainerProfiles
            .Where(t => t.IsActive)
            .Join(
                context.Users.Where(u => u.IsActive),
                t => t.UserId,
                u => u.Id,
                (t, u) => t.Id)
            .CountAsync(cancellationToken);

        var revenueThisMonth = await context.Payments
            .Where(p =>
                p.Status == PaymentStatus.Paid &&
                p.PaidAtUtc != null &&
                p.PaidAtUtc >= monthStartUtc &&
                p.PaidAtUtc < monthEndUtc)
            .SumAsync(p => (decimal?)p.AmountPaid, cancellationToken) ?? 0m;

        var staffUserIdsQuery =
            from ur in context.UserRoles
            join r in context.Roles on ur.RoleId equals r.Id
            where r.Name != null && StaffRoleNames.Contains(r.Name)
            select ur.UserId;

        var activeStaffAccounts = await context.Users
            .Where(u => u.IsActive && staffUserIdsQuery.Contains(u.Id))
            .CountAsync(cancellationToken);

        var deactivatedStaffAccounts = await context.Users
            .Where(u => !u.IsActive && staffUserIdsQuery.Contains(u.Id))
            .CountAsync(cancellationToken);

        var dailyPrice = await context.DailyPassSettings
            .OrderBy(d => d.Id)
            .Select(d => (decimal?)d.Price)
            .FirstOrDefaultAsync(cancellationToken);

        var trainerFee = await context.TrainerFeeSettings
            .OrderBy(t => t.Id)
            .Select(t => (decimal?)t.MonthlyFee)
            .FirstOrDefaultAsync(cancellationToken);

        var activePackages = await context.MembershipPackages
            .CountAsync(p => p.IsActive, cancellationToken);

        var runningDiscountOffers = await context.DiscountOffers
            .CountAsync(o => o.StartDate <= today && o.EndDate >= today, cancellationToken);

        var trainerUserIdsQuery =
            from ur in context.UserRoles
            join r in context.Roles on ur.RoleId equals r.Id
            where r.Name == "Trainer"
            select ur.UserId;

        var trainerAccountsWithNoProfile = await context.Users
            .Where(u =>
                u.IsActive && trainerUserIdsQuery.Contains(u.Id) &&
                !context.TrainerProfiles.Any(tp => tp.UserId == u.Id))
            .CountAsync(cancellationToken);

        var trainersWithNoShifts = await context.TrainerProfiles
            .CountAsync(t => t.IsActive && !t.Shifts.Any(), cancellationToken);

        var expiringSoon = await context.CustomerMemberships
            .Where(m =>
                m.Status != CustomerMembershipStatus.Cancelled &&
                m.StartDate <= today &&
                m.EndDate >= today)
            .OrderBy(m => m.EndDate)
            .ThenBy(m => m.Id)
            .Take(10)
            .Select(m => new ExpiringMembershipDto(
                m.CustomerRecord.FullName,
                m.MembershipPackage.Name,
                m.EndDate))
            .ToListAsync(cancellationToken);

        var recentActivity = await (
            from log in context.StaffAuditLogs
            join admin in context.Users on log.AdminUserId equals admin.Id into adminGroup
            from admin in adminGroup.DefaultIfEmpty()
            orderby log.CreatedAtUtc descending, log.Id descending
            select new RecentStaffActivityDto(
                log.Action,
                log.TargetUserName,
                log.TargetRole,
                admin != null ? (admin.UserName ?? string.Empty) : string.Empty,
                log.CreatedAtUtc))
            .Take(10)
            .ToListAsync(cancellationToken);

        return new AdminDashboardDto(
            activeMembers,
            newMembersThisMonth,
            expiringIn7Days,
            activeTrainers,
            revenueThisMonth,
            activeStaffAccounts,
            dailyPrice,
            trainerFee,
            activePackages,
            runningDiscountOffers,
            new AdminDashboardAttentionDto(
                trainerAccountsWithNoProfile,
                trainersWithNoShifts,
                deactivatedStaffAccounts),
            expiringSoon,
            recentActivity);
    }
}
