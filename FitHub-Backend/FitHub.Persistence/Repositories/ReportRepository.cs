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

    public async Task<DailyPassRawAggregation> GetDailyPassAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken)
    {
        var baseQuery = db.DailyPasses
            .AsNoTracking()
            .Select(dp => new
            {
                dp.Id,
                dp.PassDate,
                PurchaseUtc = dp.Payment.Status == PaymentStatus.Paid
                    ? (dp.Payment.PaidAtUtc ?? dp.Payment.CreatedAtUtc)
                    : dp.CreatedAtUtc,
                Channel = dp.Payment.Status == PaymentStatus.Paid
                    ? (dp.Payment.PaymentMethod == PaymentMethod.Chapa ? "Online" : "Desk")
                    : "Unknown",
                HasDiscount = dp.Payment.Status == PaymentStatus.Paid
                    && dp.Payment.Items.Any(i =>
                        i.ItemType == PaymentItemType.DailyPass
                        && i.OriginalUnitPrice != null
                        && i.DiscountPercentage > 0),
                PassRevenue = dp.Payment.Status != PaymentStatus.Paid
                    ? 0m
                    : dp.Payment.Items.Any(i => i.ItemType == PaymentItemType.DailyPass)
                        ? (dp.Payment.Items
                            .Where(i => i.ItemType == PaymentItemType.DailyPass)
                            .Sum(i => i.Quantity) > 0
                            ? dp.Payment.Items
                                .Where(i => i.ItemType == PaymentItemType.DailyPass)
                                .Sum(i => i.LineTotal)
                              / dp.Payment.Items
                                .Where(i => i.ItemType == PaymentItemType.DailyPass)
                                .Sum(i => i.Quantity)
                            : 0m)
                        : (!dp.Payment.Items.Any() && dp.Payment.CustomerMembershipId == null)
                            ? dp.Payment.AmountPaid / db.DailyPasses.Count(d2 => d2.PaymentId == dp.PaymentId)
                            : 0m
            })
            .Where(x => x.PurchaseUtc >= fromUtc && x.PurchaseUtc < toEndExclusiveUtc);

        var summary = await baseQuery
            .GroupBy(_ => 1)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                PassesSold = g.Count(),
                TotalRevenue = g.Sum(x => x.PassRevenue),
                SoldWithDiscount = g.Count(x => x.HasDiscount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        List<PeriodAggregateRow> periodRows;
        if (groupByDay)
        {
            periodRows = await baseQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc.AddHours(3).Year,
                    Month = x.PurchaseUtc.AddHours(3).Month,
                    Day = x.PurchaseUtc.AddHours(3).Day
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    g.Sum(x => x.PassRevenue),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }
        else
        {
            periodRows = await baseQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc.AddHours(3).Year,
                    Month = x.PurchaseUtc.AddHours(3).Month
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    null,
                    g.Sum(x => x.PassRevenue),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }

        var channelRows = await baseQuery
            .GroupBy(x => x.Channel)
            .Select(g => new DailyPassChannelAggregateRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.PassRevenue)))
            .ToListAsync(cancellationToken);

        var passDateRows = await baseQuery
            .GroupBy(x => x.PassDate)
            .Select(g => new
            {
                PassDate = g.Key,
                Count = g.Count(),
                Revenue = g.Sum(x => x.PassRevenue)
            })
            .ToListAsync(cancellationToken);

        var weekdayRows = passDateRows
            .GroupBy(r => r.PassDate.DayOfWeek)
            .Select(g => new DailyPassWeekdayAggregateRow(
                g.Key,
                g.Sum(r => r.Count),
                g.Sum(r => r.Revenue)))
            .ToList();

        var todayPlus7 = todayEthiopia.AddDays(7);

        var validToday = await db.DailyPasses
            .AsNoTracking()
            .CountAsync(
                dp => dp.Payment.Status == PaymentStatus.Paid && dp.PassDate == todayEthiopia,
                cancellationToken);

        var upcomingPasses = await db.DailyPasses
            .AsNoTracking()
            .CountAsync(
                dp => dp.Payment.Status == PaymentStatus.Paid
                    && dp.PassDate > todayEthiopia
                    && dp.PassDate <= todayPlus7,
                cancellationToken);

        var upcomingQuery = db.DailyPasses
            .AsNoTracking()
            .Where(dp => dp.Payment.Status == PaymentStatus.Paid
                && dp.PassDate >= todayEthiopia
                && dp.PassDate <= todayPlus7);

        var upcomingTotalCount = await upcomingQuery.CountAsync(cancellationToken);

        var upcomingRows = await upcomingQuery
            .OrderBy(dp => dp.PassDate)
            .ThenBy(dp => dp.CustomerRecord != null ? dp.CustomerRecord.FullName : "-")
            .Take(200)
            .Select(dp => new UpcomingDailyPassRawRow(
                dp.CustomerRecord != null && !string.IsNullOrWhiteSpace(dp.CustomerRecord.FullName)
                    ? dp.CustomerRecord.FullName
                    : "-",
                dp.PassDate,
                dp.Payment.PaymentMethod == PaymentMethod.Chapa ? "Online" : "Desk"))
            .ToListAsync(cancellationToken);

        return new DailyPassRawAggregation(
            PassesSold: summary?.PassesSold ?? 0,
            TotalRevenue: summary?.TotalRevenue ?? 0m,
            SoldWithDiscount: summary?.SoldWithDiscount ?? 0,
            ValidToday: validToday,
            UpcomingPasses: upcomingPasses,
            UpcomingPassesTotalCount: upcomingTotalCount,
            PeriodRows: periodRows,
            ChannelRows: channelRows,
            WeekdayRows: weekdayRows,
            UpcomingPassesRows: upcomingRows);
    }

    public async Task<DiscountRawAggregation> GetDiscountAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken)
    {
        var baseQuery = db.PaymentItems
            .AsNoTracking()
            .Where(i => i.Payment.Status == PaymentStatus.Paid)
            .Where(i => (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) >= fromUtc
                     && (i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc) < toEndExclusiveUtc)
            .Where(i => i.DiscountOfferId != null
                     || (i.OriginalUnitPrice != null && i.DiscountPercentage > 0))
            .Select(i => new
            {
                i.Id,
                i.PaymentId,
                i.ItemType,
                i.DiscountOfferId,
                OfferName = i.DiscountOffer != null ? i.DiscountOffer.Name : "Deleted offer",
                PurchaseUtc = i.Payment.PaidAtUtc ?? i.Payment.CreatedAtUtc,
                Channel = i.Payment.PaymentMethod == PaymentMethod.Chapa ? "Online" : "Desk",
                i.LineTotal,
                OriginalAmount = (i.OriginalUnitPrice ?? i.UnitPrice) * i.Quantity,
                DiscountGiven = i.OriginalUnitPrice != null
                    ? (i.OriginalUnitPrice.Value * i.Quantity - i.LineTotal > 0m
                        ? i.OriginalUnitPrice.Value * i.Quantity - i.LineTotal
                        : 0m)
                    : 0m
            });

        var summary = await baseQuery
            .GroupBy(_ => 1)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                DiscountedItems = g.Count(),
                PaymentsWithDiscount = g.Select(x => x.PaymentId).Distinct().Count(),
                TotalDiscountGiven = g.Sum(x => x.DiscountGiven),
                RevenueFromDiscounted = g.Sum(x => x.LineTotal),
                TotalOriginalAmount = g.Sum(x => x.OriginalAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        List<PeriodAggregateRow> periodRows;
        if (groupByDay)
        {
            periodRows = await baseQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc.AddHours(3).Year,
                    Month = x.PurchaseUtc.AddHours(3).Month,
                    Day = x.PurchaseUtc.AddHours(3).Day
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Day,
                    g.Sum(x => x.DiscountGiven),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }
        else
        {
            periodRows = await baseQuery
                .GroupBy(x => new
                {
                    Year = x.PurchaseUtc.AddHours(3).Year,
                    Month = x.PurchaseUtc.AddHours(3).Month
                })
                .Select(g => new PeriodAggregateRow(
                    g.Key.Year,
                    g.Key.Month,
                    null,
                    g.Sum(x => x.DiscountGiven),
                    g.Count()))
                .ToListAsync(cancellationToken);
        }

        var offerRows = await baseQuery
            .GroupBy(x => new { x.DiscountOfferId, x.OfferName })
            .Select(g => new DiscountOfferAggregateRow(
                g.Key.DiscountOfferId,
                g.Key.OfferName,
                g.Count(),
                g.Sum(x => x.DiscountGiven),
                g.Sum(x => x.LineTotal)))
            .ToListAsync(cancellationToken);

        var itemTypeRows = await baseQuery
            .GroupBy(x => x.ItemType)
            .Select(g => new DiscountItemTypeAggregateRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.DiscountGiven)))
            .ToListAsync(cancellationToken);

        var channelRows = await baseQuery
            .GroupBy(x => x.Channel)
            .Select(g => new DiscountChannelAggregateRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.DiscountGiven)))
            .ToListAsync(cancellationToken);

        var runningOffers = await db.DiscountOffers
            .AsNoTracking()
            .CountAsync(o => o.StartDate <= todayEthiopia && o.EndDate >= todayEthiopia, cancellationToken);

        var upcomingOffers = await db.DiscountOffers
            .AsNoTracking()
            .CountAsync(o => o.StartDate > todayEthiopia, cancellationToken);

        var offersTotalCount = await db.DiscountOffers
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var offersBase = await db.DiscountOffers
            .AsNoTracking()
            .OrderByDescending(o => o.StartDate)
            .ThenByDescending(o => o.Id)
            .Take(200)
            .Select(o => new
            {
                o.Id,
                o.Name,
                o.StartDate,
                o.EndDate,
                Packages = o.Packages.Select(p => new
                {
                    PackageName = p.MembershipPackage != null ? p.MembershipPackage.Name : "Unknown package",
                    p.Percentage
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        var offerUsageLookup = offerRows
            .Where(r => r.OfferId.HasValue)
            .ToDictionary(r => r.OfferId!.Value);

        var offersListRows = offersBase.Select(o =>
        {
            var packageName = o.Packages.Count == 0
                ? "Unknown package"
                : o.Packages.Count == 1
                    ? o.Packages[0].PackageName
                    : string.Join(", ", o.Packages.Select(p => p.PackageName));

            var discountPercent = o.Packages.Count == 0
                ? 0m
                : o.Packages.Max(p => p.Percentage);

            var hasUsage = offerUsageLookup.TryGetValue(o.Id, out var usage);

            return new DiscountOfferRawRow(
                Id: o.Id,
                Name: o.Name,
                PackageName: packageName,
                DiscountPercent: discountPercent,
                StartDate: o.StartDate,
                EndDate: o.EndDate,
                ItemsInRange: hasUsage ? usage!.Items : 0,
                DiscountGivenInRange: hasUsage ? usage!.DiscountGiven : 0m);
        }).ToList();

        return new DiscountRawAggregation(
            DiscountedItems: summary?.DiscountedItems ?? 0,
            PaymentsWithDiscount: summary?.PaymentsWithDiscount ?? 0,
            TotalDiscountGiven: summary?.TotalDiscountGiven ?? 0m,
            RevenueFromDiscounted: summary?.RevenueFromDiscounted ?? 0m,
            TotalOriginalAmount: summary?.TotalOriginalAmount ?? 0m,
            RunningOffers: runningOffers,
            UpcomingOffers: upcomingOffers,
            OffersTotalCount: offersTotalCount,
            PeriodRows: periodRows,
            OfferRows: offerRows,
            ItemTypeRows: itemTypeRows,
            ChannelRows: channelRows,
            OffersListRows: offersListRows);
    }
}
