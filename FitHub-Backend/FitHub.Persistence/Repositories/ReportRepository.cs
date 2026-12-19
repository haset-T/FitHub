using FitHub.Application.Reports;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public sealed class ReportRepository(FitHubDbContext db) : IReportRepository
{
    public async Task<RevenueRawAggregation> GetRevenueAggregationAsync(
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken)
    {
        var paidQuery = db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Paid)
            .Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) >= fromUtc
                     && (p.PaidAtUtc ?? p.CreatedAtUtc) < toEndExclusiveUtc);

        var paidSummary = await paidQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalRevenue = g.Sum(p => p.AmountPaid),
                PaidCount = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var needsReviewSummary = await db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.PaidNeedsReview)
            .Where(p => (p.PaidAtUtc ?? p.CreatedAtUtc) >= fromUtc
                     && (p.PaidAtUtc ?? p.CreatedAtUtc) < toEndExclusiveUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Amount = g.Sum(p => p.AmountPaid)
            })
            .FirstOrDefaultAsync(cancellationToken);

        List<PeriodAggregateRow> periodRows;
        if (groupByDay)
        {
            periodRows = await paidQuery
                .GroupBy(p => new
                {
                    Year = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Year,
                    Month = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Month,
                    Day = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Day
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    g.Sum(p => p.AmountPaid),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }
        else
        {
            periodRows = await paidQuery
                .GroupBy(p => new
                {
                    Year = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Year,
                    Month = (p.PaidAtUtc ?? p.CreatedAtUtc).AddHours(3).Month
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    null,
                    g.Sum(p => p.AmountPaid),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }

        var methodRows = await paidQuery
            .GroupBy(p => p.PaymentMethod)
            .Select(g => new MethodAggregateRow(
                g.Key,
                g.Sum(p => p.AmountPaid),
                g.Count()))
            .ToListAsync(cancellationToken);

        var paidItemsQuery = db.PaymentItems
            .AsNoTracking()
            .Where(i => i.Payment.Status == PaymentStatus.Paid)
            .Where(i => (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) >= fromUtc
                     && (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) < toEndExclusiveUtc);

        var itemTypeRows = await paidItemsQuery
            .GroupBy(i => i.ItemType)
            .Select(g => new ItemTypeAggregateRow(
                g.Key,
                g.Sum(i => i.LineTotal),
                g.Count()))
            .ToListAsync(cancellationToken);

        var discountSummary = await paidItemsQuery
            .Where(i => i.OriginalUnitPrice != null && i.DiscountPercentage > 0)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Amount = g.Sum(i => i.OriginalUnitPrice!.Value * i.Quantity - i.LineTotal),
                ItemCount = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        var otherSummary = await paidQuery
            .Select(p => new
            {
                Residual = p.AmountPaid - (p.Items.Sum(i => (decimal?)i.LineTotal) ?? 0m)
            })
            .Where(x => x.Residual != 0m)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Revenue = g.Sum(x => x.Residual),
                Count = g.Count()
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new RevenueRawAggregation(
            TotalRevenue: paidSummary?.TotalRevenue ?? 0m,
            PaidCount: paidSummary?.PaidCount ?? 0,
            NeedsReviewCount: needsReviewSummary?.Count ?? 0,
            NeedsReviewAmount: needsReviewSummary?.Amount ?? 0m,
            DiscountsGivenAmount: discountSummary?.Amount ?? 0m,
            DiscountsGivenItemCount: discountSummary?.ItemCount ?? 0,
            PeriodRows: periodRows,
            MethodRows: methodRows,
            ItemTypeRows: itemTypeRows,
            OtherRevenue: otherSummary?.Revenue ?? 0m,
            OtherPaymentsCount: otherSummary?.Count ?? 0);
    }

    public async Task<MembershipRawAggregation> GetMembershipAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken)
    {
        var activeQuery = db.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.Status != CustomerMembershipStatus.Cancelled
                     && m.StartDate <= todayEthiopia
                     && m.EndDate >= todayEthiopia);

        var activeNow = await activeQuery.CountAsync(cancellationToken);

        var scheduledCount = await db.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.Status != CustomerMembershipStatus.Cancelled
                     && m.StartDate > todayEthiopia)
            .CountAsync(cancellationToken);

        var sevenDaysEnd = todayEthiopia.AddDays(7);
        var expiringIn7Days = await activeQuery
            .Where(m => m.EndDate <= sevenDaysEnd)
            .CountAsync(cancellationToken);

        var thirtyDaysEnd = todayEthiopia.AddDays(30);
        var expiringSoonQuery = activeQuery
            .Where(m => m.EndDate <= thirtyDaysEnd);

        var expiringSoonTotalCount = await expiringSoonQuery.CountAsync(cancellationToken);

        var expiringSoonRows = await expiringSoonQuery
            .OrderBy(m => m.EndDate)
            .ThenBy(m => m.CustomerRecord != null ? m.CustomerRecord.FullName : "-")
            .Take(200)
            .Select(m => new ExpiringMembershipRawRow(
                m.CustomerRecord != null ? m.CustomerRecord.FullName : "-",
                m.MembershipPackage != null ? m.MembershipPackage.Name : "Unknown package",
                m.EndDate))
            .ToListAsync(cancellationToken);

        var soldQuery = db.CustomerMemberships
            .AsNoTracking()
            .Select(m => new
            {
                m.Id,
                m.MembershipPackageId,
                PackageName = m.MembershipPackage != null ? m.MembershipPackage.Name : "Unknown package",
                m.CreatedAtUtc,
                EarliestPaid = db.Payments
                    .Where(p => p.CustomerMembershipId == m.Id && p.Status == PaymentStatus.Paid)
                    .OrderBy(p => p.PaidAtUtc ?? p.CreatedAtUtc)
                    .ThenBy(p => p.Id)
                    .Select(p => new
                    {
                        PaidUtc = p.PaidAtUtc ?? p.CreatedAtUtc,
                        p.PaymentMethod,
                        Revenue = p.Items.Any()
                            ? p.Items.Where(i => i.ItemType == PaymentItemType.Membership).Sum(i => i.LineTotal)
                            : p.AmountPaid,
                        HasDiscount = p.Items.Any(i =>
                            i.ItemType == PaymentItemType.Membership
                            && i.OriginalUnitPrice != null
                            && i.DiscountPercentage > 0)
                    })
                    .FirstOrDefault()
            })
            .Select(x => new
            {
                x.Id,
                x.MembershipPackageId,
                x.PackageName,
                PurchaseUtc = x.EarliestPaid != null ? (DateTime?)x.EarliestPaid.PaidUtc : x.CreatedAtUtc,
                Channel = x.EarliestPaid == null
                    ? "Unknown"
                    : (x.EarliestPaid.PaymentMethod == PaymentMethod.Chapa ? "Online" : "Desk"),
                Revenue = x.EarliestPaid != null ? x.EarliestPaid.Revenue : 0m,
                HasDiscount = x.EarliestPaid != null && x.EarliestPaid.HasDiscount
            })
            .Where(x => x.PurchaseUtc != null
                     && x.PurchaseUtc >= fromUtc
                     && x.PurchaseUtc < toEndExclusiveUtc);

        var soldSummary = await soldQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                NewSold = g.Count(),
                SoldWithDiscount = g.Count(x => x.HasDiscount),
                TotalRevenue = g.Sum(x => x.Revenue)
            })
            .FirstOrDefaultAsync(cancellationToken);

        List<PeriodAggregateRow> periodRows;
        if (groupByDay)
        {
            periodRows = await soldQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc!.Value.AddHours(3).Year,
                    Month = x.PurchaseUtc!.Value.AddHours(3).Month,
                    Day = x.PurchaseUtc!.Value.AddHours(3).Day
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    g.Sum(x => x.Revenue),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }
        else
        {
            periodRows = await soldQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc!.Value.AddHours(3).Year,
                    Month = x.PurchaseUtc!.Value.AddHours(3).Month
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    null,
                    g.Sum(x => x.Revenue),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }

        var packageRows = await soldQuery
            .GroupBy(x => new { x.MembershipPackageId, x.PackageName })
            .Select(g => new MembershipPackageAggregateRow(
                g.Key.MembershipPackageId,
                g.Key.PackageName,
                g.Count(),
                g.Sum(x => x.Revenue)))
            .ToListAsync(cancellationToken);

        var channelRows = await soldQuery
            .GroupBy(x => x.Channel)
            .Select(g => new MembershipChannelAggregateRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.Revenue)))
            .ToListAsync(cancellationToken);

        return new MembershipRawAggregation(
            NewSold: soldSummary?.NewSold ?? 0,
            SoldWithDiscount: soldSummary?.SoldWithDiscount ?? 0,
            TotalRevenue: soldSummary?.TotalRevenue ?? 0m,
            ActiveNow: activeNow,
            ScheduledCount: scheduledCount,
            ExpiringIn7Days: expiringIn7Days,
            ExpiringSoonTotalCount: expiringSoonTotalCount,
            PeriodRows: periodRows,
            PackageRows: packageRows,
            ChannelRows: channelRows,
            ExpiringSoonRows: expiringSoonRows);
    }
}
