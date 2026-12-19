using System.Globalization;
using FitHub.Domain.Entities;

namespace FitHub.Application.Reports;

public sealed class ReportService(IReportRepository repository)
{
    public async Task<ReportResult<RevenueReportDto>> GetRevenueReportAsync(
        string? fromDateRaw,
        string? toDateRaw,
        CancellationToken cancellationToken)
    {
        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (error, fromDate, toDate, groupByDay, fromUtc, toEndExclusiveUtc) =
            ReportDateRangeHelper.Resolve(fromDateRaw, toDateRaw, todayEthiopia);

        if (error is not null)
        {
            return ReportResult<RevenueReportDto>.Fail(error);
        }

        var raw = await repository.GetRevenueAggregationAsync(
            fromUtc,
            toEndExclusiveUtc,
            groupByDay,
            cancellationToken);

        var totalRevenue = RoundMoney(raw.TotalRevenue);
        var averagePayment = raw.PaidCount == 0
            ? 0m
            : RoundMoney(totalRevenue / raw.PaidCount);

        var byPeriod = BuildPeriods(fromDate, toDate, groupByDay, raw.PeriodRows);
        var byMethod = BuildMethods(raw.MethodRows);
        var byItemType = BuildItemTypes(raw.ItemTypeRows, raw.OtherRevenue, raw.OtherPaymentsCount);

        var dto = new RevenueReportDto(
            FromDate: fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TodayEthiopia: todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            GroupBy: groupByDay ? "day" : "month",
            TotalRevenue: totalRevenue,
            PaidCount: raw.PaidCount,
            AveragePayment: averagePayment,
            NeedsReview: new NeedsReviewSummaryDto(
                Count: raw.NeedsReviewCount,
                Amount: RoundMoney(raw.NeedsReviewAmount)),
            DiscountsGiven: new DiscountSummaryDto(
                Amount: RoundMoney(raw.DiscountsGivenAmount),
                ItemCount: raw.DiscountsGivenItemCount),
            ByPeriod: byPeriod,
            ByMethod: byMethod,
            ByItemType: byItemType);

        return ReportResult<RevenueReportDto>.Success(dto);
    }

    public async Task<ReportResult<MembershipReportDto>> GetMembershipReportAsync(
        string? fromDateRaw,
        string? toDateRaw,
        CancellationToken cancellationToken)
    {
        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (error, fromDate, toDate, groupByDay, fromUtc, toEndExclusiveUtc) =
            ReportDateRangeHelper.Resolve(fromDateRaw, toDateRaw, todayEthiopia);

        if (error is not null)
        {
            return ReportResult<MembershipReportDto>.Fail(error);
        }

        var raw = await repository.GetMembershipAggregationAsync(
            todayEthiopia,
            fromUtc,
            toEndExclusiveUtc,
            groupByDay,
            cancellationToken);

        var byPeriod = BuildPeriods(fromDate, toDate, groupByDay, raw.PeriodRows)
            .Select(p => new MembershipPeriodDto(p.Period, p.Label, p.Count, p.Revenue))
            .ToList();

        var byPackage = raw.PackageRows
            .OrderByDescending(p => p.Revenue)
            .ThenByDescending(p => p.Count)
            .ThenBy(p => p.PackageName)
            .Select(p => new MembershipPackageDto(p.PackageName, p.Count, RoundMoney(p.Revenue)))
            .ToList();

        var channelLookup = raw.ChannelRows.ToDictionary(c => c.Channel);
        var byChannel = new[] { "Desk", "Online", "Unknown" }
            .Select(ch =>
            {
                channelLookup.TryGetValue(ch, out var row);
                return new MembershipChannelDto(ch, row?.Count ?? 0, RoundMoney(row?.Revenue ?? 0m));
            })
            .ToList();

        var expiringSoon = raw.ExpiringSoonRows
            .Select(r => new ExpiringMembershipDto(
                r.CustomerName,
                r.PackageName,
                r.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.EndDate.DayNumber - todayEthiopia.DayNumber))
            .ToList();

        var dto = new MembershipReportDto(
            FromDate: fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TodayEthiopia: todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            GroupBy: groupByDay ? "day" : "month",
            NewSold: raw.NewSold,
            SoldWithDiscount: raw.SoldWithDiscount,
            TotalRevenue: RoundMoney(raw.TotalRevenue),
            ActiveNow: raw.ActiveNow,
            ScheduledCount: raw.ScheduledCount,
            ExpiringIn7Days: raw.ExpiringIn7Days,
            ExpiringSoonTotalCount: raw.ExpiringSoonTotalCount,
            ByPeriod: byPeriod,
            ByPackage: byPackage,
            ByChannel: byChannel,
            ExpiringSoon: expiringSoon);

        return ReportResult<MembershipReportDto>.Success(dto);
    }

    public byte[] BuildMembershipCsv(MembershipReportDto report)
    {
        var csv = new CsvExportBuilder();
        csv.AddTitleRow($"Membership Report ({report.FromDate} to {report.ToDate})");
        csv.AddBlankRow();

        csv.AddSection(
            "Summary",
            ["Metric", "Value"],
            [
                ["From Date", report.FromDate],
                ["To Date", report.ToDate],
                ["Group By", report.GroupBy],
                ["New Memberships Sold", report.NewSold.ToString(CultureInfo.InvariantCulture)],
                ["Sold With Discount", report.SoldWithDiscount.ToString(CultureInfo.InvariantCulture)],
                ["Total Revenue (ETB)", FormatMoney(report.TotalRevenue)],
                ["Active Today (Today)", report.ActiveNow.ToString(CultureInfo.InvariantCulture)],
                ["Scheduled Start Later (Today)", report.ScheduledCount.ToString(CultureInfo.InvariantCulture)],
                ["Expiring in 7 Days (Today)", report.ExpiringIn7Days.ToString(CultureInfo.InvariantCulture)],
                ["Expiring in 30 Days Total (Today)", report.ExpiringSoonTotalCount.ToString(CultureInfo.InvariantCulture)]
            ]);

        csv.AddSection(
            "By Period",
            ["Period", "Label", "Memberships", "Revenue (ETB)"],
            report.ByPeriod.Select(p => (IReadOnlyList<string>)
            [
                p.Period,
                p.Label,
                p.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(p.Revenue)
            ]));

        csv.AddSection(
            "By Package",
            ["Package", "Memberships", "Revenue (ETB)"],
            report.ByPackage.Select(p => (IReadOnlyList<string>)
            [
                p.PackageName,
                p.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(p.Revenue)
            ]));

        csv.AddSection(
            "By Channel",
            ["Channel", "Memberships", "Revenue (ETB)"],
            report.ByChannel.Select(c => (IReadOnlyList<string>)
            [
                c.Channel,
                c.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(c.Revenue)
            ]));

        csv.AddSection(
            "Expiring Soon",
            ["Customer", "Package", "End Date", "Days Left"],
            report.ExpiringSoon.Select(e => (IReadOnlyList<string>)
            [
                e.CustomerName,
                e.PackageName,
                e.EndDate,
                e.DaysLeft.ToString(CultureInfo.InvariantCulture)
            ]));

        return csv.BuildUtf8WithBom();
    }

    public byte[] BuildRevenueCsv(RevenueReportDto report)
    {
        var csv = new CsvExportBuilder();
        csv.AddTitleRow($"Revenue Report ({report.FromDate} to {report.ToDate})");
        csv.AddBlankRow();

        csv.AddSection(
            "Summary",
            ["Metric", "Value"],
            [
                ["From Date", report.FromDate],
                ["To Date", report.ToDate],
                ["Group By", report.GroupBy],
                ["Total Revenue (ETB)", FormatMoney(report.TotalRevenue)],
                ["Paid Payments", report.PaidCount.ToString(CultureInfo.InvariantCulture)],
                ["Average Payment (ETB)", FormatMoney(report.AveragePayment)],
                ["Discounts Given (ETB)", FormatMoney(report.DiscountsGiven.Amount)],
                ["Discounted Items", report.DiscountsGiven.ItemCount.ToString(CultureInfo.InvariantCulture)],
                ["Needs Review Count", report.NeedsReview.Count.ToString(CultureInfo.InvariantCulture)],
                ["Needs Review Amount (ETB)", FormatMoney(report.NeedsReview.Amount)]
            ]);

        csv.AddSection(
            "By Period",
            ["Period", "Label", "Revenue (ETB)", "Payments"],
            report.ByPeriod.Select(p => (IReadOnlyList<string>)
            [
                p.Period,
                p.Label,
                FormatMoney(p.Revenue),
                p.Count.ToString(CultureInfo.InvariantCulture)
            ]));

        csv.AddSection(
            "By Method",
            ["Method", "Revenue (ETB)", "Payments"],
            report.ByMethod.Select(m => (IReadOnlyList<string>)
            [
                m.Method,
                FormatMoney(m.Revenue),
                m.Count.ToString(CultureInfo.InvariantCulture)
            ]));

        csv.AddSection(
            "By Item Type",
            ["Item Type", "Count Type", "Revenue (ETB)", "Count"],
            report.ByItemType.Select(t => (IReadOnlyList<string>)
            [
                t.ItemType,
                t.CountType,
                FormatMoney(t.Revenue),
                t.Count.ToString(CultureInfo.InvariantCulture)
            ]));

        return csv.BuildUtf8WithBom();
    }

    private static IReadOnlyList<RevenuePeriodDto> BuildPeriods(
        DateOnly fromDate,
        DateOnly toDate,
        bool groupByDay,
        IReadOnlyList<PeriodAggregateRow> rows)
    {
        var result = new List<RevenuePeriodDto>();

        if (groupByDay)
        {
            var lookup = rows.ToDictionary(r => (r.Year, r.Month, r.Day ?? 1));
            for (var d = fromDate; d <= toDate; d = d.AddDays(1))
            {
                lookup.TryGetValue((d.Year, d.Month, d.Day), out var row);
                result.Add(new RevenuePeriodDto(
                    Period: d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Label: d.ToString("MMM d", CultureInfo.InvariantCulture),
                    Revenue: RoundMoney(row?.Revenue ?? 0m),
                    Count: row?.Count ?? 0));
            }
        }
        else
        {
            var lookup = rows.ToDictionary(r => (r.Year, r.Month));
            var current = new DateOnly(fromDate.Year, fromDate.Month, 1);
            var endMonth = new DateOnly(toDate.Year, toDate.Month, 1);

            while (current <= endMonth)
            {
                lookup.TryGetValue((current.Year, current.Month), out var row);
                result.Add(new RevenuePeriodDto(
                    Period: current.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    Label: current.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                    Revenue: RoundMoney(row?.Revenue ?? 0m),
                    Count: row?.Count ?? 0));

                current = current.AddMonths(1);
            }
        }

        return result;
    }

    private static IReadOnlyList<RevenueMethodDto> BuildMethods(IReadOnlyList<MethodAggregateRow> rows)
    {
        var lookup = rows.ToDictionary(r => r.Method);
        var methods = new[] { PaymentMethod.Cash, PaymentMethod.BankTransfer, PaymentMethod.Chapa };

        return methods.Select(method =>
        {
            lookup.TryGetValue(method, out var row);
            return new RevenueMethodDto(
                Method: method.ToString(),
                Revenue: RoundMoney(row?.Revenue ?? 0m),
                Count: row?.Count ?? 0);
        }).ToList();
    }

    private static IReadOnlyList<RevenueItemTypeDto> BuildItemTypes(
        IReadOnlyList<ItemTypeAggregateRow> rows,
        decimal otherRevenueRaw,
        int otherPaymentsCount)
    {
        var lookup = rows.ToDictionary(r => r.ItemType);

        lookup.TryGetValue(PaymentItemType.Membership, out var membershipRow);
        lookup.TryGetValue(PaymentItemType.DailyPass, out var dailyPassRow);

        var membershipRevenue = RoundMoney(membershipRow?.Revenue ?? 0m);
        var dailyPassRevenue = RoundMoney(dailyPassRow?.Revenue ?? 0m);
        var otherRevenue = RoundMoney(otherRevenueRaw);

        return
        [
            new RevenueItemTypeDto(
                ItemType: PaymentItemType.Membership.ToString(),
                CountType: "lineItems",
                Revenue: membershipRevenue,
                Count: membershipRow?.ItemCount ?? 0),
            new RevenueItemTypeDto(
                ItemType: PaymentItemType.DailyPass.ToString(),
                CountType: "lineItems",
                Revenue: dailyPassRevenue,
                Count: dailyPassRow?.ItemCount ?? 0),
            new RevenueItemTypeDto(
                ItemType: "Other",
                CountType: "payments",
                Revenue: otherRevenue,
                Count: otherPaymentsCount)
        ];
    }

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string FormatMoney(decimal value) =>
        RoundMoney(value).ToString("0.00", CultureInfo.InvariantCulture);

    public async Task<ReportResult<DailyPassReportDto>> GetDailyPassReportAsync(
        string? fromDateRaw,
        string? toDateRaw,
        CancellationToken cancellationToken)
    {
        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (error, fromDate, toDate, groupByDay, fromUtc, toEndExclusiveUtc) =
            ReportDateRangeHelper.Resolve(fromDateRaw, toDateRaw, todayEthiopia);

        if (error is not null)
        {
            return ReportResult<DailyPassReportDto>.Fail(error);
        }

        var raw = await repository.GetDailyPassAggregationAsync(
            todayEthiopia,
            fromUtc,
            toEndExclusiveUtc,
            groupByDay,
            cancellationToken);

        var totalRevenue = RoundMoney(raw.TotalRevenue);
        var averagePerPass = raw.PassesSold == 0
            ? 0m
            : RoundMoney(totalRevenue / raw.PassesSold);

        var byPeriod = ReconcilePeriods(
            BuildPeriods(fromDate, toDate, groupByDay, raw.PeriodRows)
                .Select(p => new DailyPassPeriodDto(p.Period, p.Label, p.Count, p.Revenue))
                .ToList(),
            totalRevenue);

        var byChannel = BuildDailyPassChannels(raw.ChannelRows, totalRevenue);
        var byWeekday = BuildDailyPassWeekdays(raw.WeekdayRows, totalRevenue);

        var upcomingList = raw.UpcomingPassesRows
            .Select(r => new UpcomingDailyPassDto(
                CustomerName: r.CustomerName,
                PassDate: r.PassDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Channel: r.Channel,
                DaysFromToday: r.PassDate.DayNumber - todayEthiopia.DayNumber))
            .ToList();

        var dto = new DailyPassReportDto(
            FromDate: fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TodayEthiopia: todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            GroupBy: groupByDay ? "day" : "month",
            PassesSold: raw.PassesSold,
            TotalRevenue: totalRevenue,
            SoldWithDiscount: raw.SoldWithDiscount,
            AveragePerPass: averagePerPass,
            ValidToday: raw.ValidToday,
            UpcomingPasses: raw.UpcomingPasses,
            UpcomingPassesTotalCount: raw.UpcomingPassesTotalCount,
            ByPeriod: byPeriod,
            ByChannel: byChannel,
            ByWeekday: byWeekday,
            UpcomingPassesList: upcomingList);

        return ReportResult<DailyPassReportDto>.Success(dto);
    }

    public byte[] BuildDailyPassCsv(DailyPassReportDto report)
    {
        var csv = new CsvExportBuilder();
        csv.AddTitleRow($"Daily Pass Report ({report.FromDate} to {report.ToDate})");
        csv.AddBlankRow();

        csv.AddSection(
            "Summary",
            ["Metric", "Value"],
            [
                ["From Date", report.FromDate],
                ["To Date", report.ToDate],
                ["Today (Ethiopia)", report.TodayEthiopia],
                ["Group By", report.GroupBy],
                ["Passes Sold (In Range)", report.PassesSold.ToString(CultureInfo.InvariantCulture)],
                ["Daily Pass Revenue (ETB)", FormatMoney(report.TotalRevenue)],
                ["Average Per Pass (ETB)", FormatMoney(report.AveragePerPass)],
                ["Sold With Discount (In Range)", report.SoldWithDiscount.ToString(CultureInfo.InvariantCulture)],
                ["Valid Today (Today)", report.ValidToday.ToString(CultureInfo.InvariantCulture)],
                ["Upcoming 7 Days (Today)", report.UpcomingPasses.ToString(CultureInfo.InvariantCulture)]
            ]);

        csv.AddSection(
            "By period",
            ["Period", "Label", "Passes", "Revenue (ETB)"],
            report.ByPeriod.Select(row => (IReadOnlyList<string>)
            [
                row.Period,
                row.Label,
                row.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.Revenue)
            ]));

        csv.AddSection(
            "By channel",
            ["Channel", "Passes", "Revenue (ETB)"],
            report.ByChannel.Select(row => (IReadOnlyList<string>)
            [
                row.Channel,
                row.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.Revenue)
            ]));

        csv.AddSection(
            "By weekday",
            ["Weekday", "Passes", "Revenue (ETB)"],
            report.ByWeekday.Select(row => (IReadOnlyList<string>)
            [
                row.Weekday,
                row.Count.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.Revenue)
            ]));

        csv.AddSection(
            "Upcoming passes",
            ["Customer", "Pass date", "Channel", "Days from today"],
            report.UpcomingPassesList.Select(row => (IReadOnlyList<string>)
            [
                row.CustomerName,
                row.PassDate,
                row.Channel,
                row.DaysFromToday.ToString(CultureInfo.InvariantCulture)
            ]));

        return csv.BuildUtf8WithBom();
    }

    private static IReadOnlyList<DailyPassPeriodDto> ReconcilePeriods(
        List<DailyPassPeriodDto> rows,
        decimal targetTotal)
    {
        if (rows.Count == 0)
        {
            return rows;
        }

        var diff = targetTotal - rows.Sum(r => r.Revenue);
        if (diff != 0m)
        {
            var last = rows[^1];
            rows[^1] = last with { Revenue = last.Revenue + diff };
        }

        return rows;
    }

    private static IReadOnlyList<DailyPassChannelDto> BuildDailyPassChannels(
        IReadOnlyList<DailyPassChannelAggregateRow> rows,
        decimal targetTotal)
    {
        string[] orderedChannels = ["Desk", "Online", "Unknown"];
        var lookup = rows.ToDictionary(r => r.Channel, StringComparer.OrdinalIgnoreCase);

        var result = new List<DailyPassChannelDto>(orderedChannels.Length);
        foreach (var channel in orderedChannels)
        {
            if (lookup.TryGetValue(channel, out var row))
            {
                result.Add(new DailyPassChannelDto(channel, row.Count, RoundMoney(row.Revenue)));
            }
            else
            {
                result.Add(new DailyPassChannelDto(channel, 0, 0m));
            }
        }

        var diff = targetTotal - result.Sum(r => r.Revenue);
        if (diff != 0m)
        {
            var targetIndex = result.FindLastIndex(r => r.Count > 0 || r.Revenue != 0m);
            if (targetIndex < 0)
            {
                targetIndex = result.Count - 1;
            }
            var target = result[targetIndex];
            result[targetIndex] = target with { Revenue = target.Revenue + diff };
        }

        return result;
    }

    private static IReadOnlyList<DailyPassWeekdayDto> BuildDailyPassWeekdays(
        IReadOnlyList<DailyPassWeekdayAggregateRow> rows,
        decimal targetTotal)
    {
        DayOfWeek[] orderedDays =
        [
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        ];

        var lookup = rows.ToDictionary(r => r.Weekday);
        var result = new List<DailyPassWeekdayDto>(orderedDays.Length);
        foreach (var day in orderedDays)
        {
            if (lookup.TryGetValue(day, out var row))
            {
                result.Add(new DailyPassWeekdayDto(day.ToString(), row.Count, RoundMoney(row.Revenue)));
            }
            else
            {
                result.Add(new DailyPassWeekdayDto(day.ToString(), 0, 0m));
            }
        }

        var diff = targetTotal - result.Sum(r => r.Revenue);
        if (diff != 0m)
        {
            var targetIndex = result.FindLastIndex(r => r.Count > 0 || r.Revenue != 0m);
            if (targetIndex < 0)
            {
                targetIndex = result.Count - 1;
            }
            var target = result[targetIndex];
            result[targetIndex] = target with { Revenue = target.Revenue + diff };
        }

        return result;
    }

    public async Task<ReportResult<DiscountReportDto>> GetDiscountReportAsync(
        string? fromDateRaw,
        string? toDateRaw,
        CancellationToken cancellationToken)
    {
        var todayEthiopia = ReportDateRangeHelper.GetTodayEthiopia();
        var (error, fromDate, toDate, groupByDay, fromUtc, toEndExclusiveUtc) =
            ReportDateRangeHelper.Resolve(fromDateRaw, toDateRaw, todayEthiopia);

        if (error is not null)
        {
            return ReportResult<DiscountReportDto>.Fail(error);
        }

        var raw = await repository.GetDiscountAggregationAsync(
            todayEthiopia,
            fromUtc,
            toEndExclusiveUtc,
            groupByDay,
            cancellationToken);

        var totalDiscountGiven = RoundMoney(raw.TotalDiscountGiven);
        var revenueFromDiscounted = RoundMoney(raw.RevenueFromDiscounted);
        var totalOriginalAmount = RoundMoney(raw.TotalOriginalAmount);

        var averageDiscountPercent = totalOriginalAmount == 0m
            ? 0m
            : RoundMoney((totalDiscountGiven / totalOriginalAmount) * 100m);

        var denominator = revenueFromDiscounted + totalDiscountGiven;
        var discountShareOfRevenue = denominator == 0m
            ? 0m
            : RoundMoney((totalDiscountGiven / denominator) * 100m);

        var byPeriod = ReconcileDiscountPeriods(
            BuildPeriods(fromDate, toDate, groupByDay, raw.PeriodRows)
                .Select(p => new DiscountPeriodDto(p.Period, p.Label, p.Count, p.Revenue))
                .ToList(),
            totalDiscountGiven);

        var byOffer = BuildDiscountOffers(raw.OfferRows, totalDiscountGiven);
        var byItemType = BuildDiscountItemTypes(raw.ItemTypeRows, totalDiscountGiven);
        var byChannel = BuildDiscountChannels(raw.ChannelRows, totalDiscountGiven);

        var offersList = raw.OffersListRows
            .Select(o => new DiscountOfferListItemDto(
                Id: o.Id,
                Name: o.Name,
                PackageName: o.PackageName,
                DiscountPercent: RoundMoney(o.DiscountPercent),
                StartDate: o.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EndDate: o.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Status: todayEthiopia < o.StartDate
                    ? "Upcoming"
                    : todayEthiopia > o.EndDate
                        ? "Ended"
                        : "Running",
                ItemsInRange: o.ItemsInRange,
                DiscountGivenInRange: RoundMoney(o.DiscountGivenInRange)))
            .ToList();

        var dto = new DiscountReportDto(
            FromDate: fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate: toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TodayEthiopia: todayEthiopia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            GroupBy: groupByDay ? "day" : "month",
            DiscountedItems: raw.DiscountedItems,
            PaymentsWithDiscount: raw.PaymentsWithDiscount,
            TotalDiscountGiven: totalDiscountGiven,
            RevenueFromDiscounted: revenueFromDiscounted,
            AverageDiscountPercent: averageDiscountPercent,
            DiscountShareOfRevenue: discountShareOfRevenue,
            RunningOffers: raw.RunningOffers,
            UpcomingOffers: raw.UpcomingOffers,
            OffersTotalCount: raw.OffersTotalCount,
            ByPeriod: byPeriod,
            ByOffer: byOffer,
            ByItemType: byItemType,
            ByChannel: byChannel,
            OffersList: offersList);

        return ReportResult<DiscountReportDto>.Success(dto);
    }

    public byte[] BuildDiscountCsv(DiscountReportDto report)
    {
        var csv = new CsvExportBuilder();
        csv.AddTitleRow($"Discount Usage Report ({report.FromDate} to {report.ToDate})");
        csv.AddBlankRow();

        csv.AddSection(
            "Summary",
            ["Metric", "Value"],
            [
                ["From Date", report.FromDate],
                ["To Date", report.ToDate],
                ["Today (Ethiopia)", report.TodayEthiopia],
                ["Group By", report.GroupBy],
                ["Discount Given (ETB)", FormatMoney(report.TotalDiscountGiven)],
                ["Discounted Items", report.DiscountedItems.ToString(CultureInfo.InvariantCulture)],
                ["Payments With Discount", report.PaymentsWithDiscount.ToString(CultureInfo.InvariantCulture)],
                ["Revenue From Discounted (ETB)", FormatMoney(report.RevenueFromDiscounted)],
                ["Average Discount (%)", FormatMoney(report.AverageDiscountPercent)],
                ["Discount Share Of Revenue (%)", FormatMoney(report.DiscountShareOfRevenue)],
                ["Running Offers (Today)", report.RunningOffers.ToString(CultureInfo.InvariantCulture)],
                ["Upcoming Offers (Today)", report.UpcomingOffers.ToString(CultureInfo.InvariantCulture)]
            ]);

        csv.AddSection(
            "By period",
            ["Period", "Label", "Items", "Discount Given (ETB)"],
            report.ByPeriod.Select(row => (IReadOnlyList<string>)
            [
                row.Period,
                row.Label,
                row.Items.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.DiscountGiven)
            ]));

        csv.AddSection(
            "By offer",
            ["Offer", "Items", "Discount Given (ETB)", "Revenue (ETB)"],
            report.ByOffer.Select(row => (IReadOnlyList<string>)
            [
                row.OfferName,
                row.Items.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.DiscountGiven),
                FormatMoney(row.Revenue)
            ]));

        csv.AddSection(
            "By item type",
            ["Item Type", "Items", "Discount Given (ETB)"],
            report.ByItemType.Select(row => (IReadOnlyList<string>)
            [
                row.ItemType,
                row.Items.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.DiscountGiven)
            ]));

        csv.AddSection(
            "By channel",
            ["Channel", "Items", "Discount Given (ETB)"],
            report.ByChannel.Select(row => (IReadOnlyList<string>)
            [
                row.Channel,
                row.Items.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.DiscountGiven)
            ]));

        csv.AddSection(
            "Offers",
            ["Offer", "Package", "Discount (%)", "Start Date", "End Date", "Status", "Used", "Discount Given (ETB)"],
            report.OffersList.Select(row => (IReadOnlyList<string>)
            [
                row.Name,
                row.PackageName,
                FormatMoney(row.DiscountPercent),
                row.StartDate,
                row.EndDate,
                row.Status,
                row.ItemsInRange.ToString(CultureInfo.InvariantCulture),
                FormatMoney(row.DiscountGivenInRange)
            ]));

        return csv.BuildUtf8WithBom();
    }

    private static IReadOnlyList<DiscountPeriodDto> ReconcileDiscountPeriods(
        List<DiscountPeriodDto> rows,
        decimal targetTotal)
    {
        if (rows.Count == 0)
        {
            return rows;
        }

        var diff = targetTotal - rows.Sum(r => r.DiscountGiven);
        if (diff != 0m)
        {
            var targetIndex = rows.FindLastIndex(r => r.Items > 0 || r.DiscountGiven != 0m);
            if (targetIndex < 0)
            {
                targetIndex = rows.Count - 1;
            }
            var target = rows[targetIndex];
            rows[targetIndex] = target with { DiscountGiven = target.DiscountGiven + diff };
        }

        return rows;
    }

    private static IReadOnlyList<DiscountOfferBreakdownDto> BuildDiscountOffers(
        IReadOnlyList<DiscountOfferAggregateRow> rows,
        decimal targetTotal)
    {
        var result = rows
            .OrderByDescending(r => r.DiscountGiven)
            .ThenBy(r => r.OfferName, StringComparer.OrdinalIgnoreCase)
            .Select(r => new DiscountOfferBreakdownDto(
                r.OfferId,
                r.OfferName,
                r.Items,
                RoundMoney(r.DiscountGiven),
                RoundMoney(r.Revenue)))
            .ToList();

        if (result.Count > 0)
        {
            var diff = targetTotal - result.Sum(r => r.DiscountGiven);
            if (diff != 0m)
            {
                var targetIndex = result.FindLastIndex(r => r.Items > 0 || r.DiscountGiven != 0m);
                if (targetIndex < 0)
                {
                    targetIndex = result.Count - 1;
                }
                var target = result[targetIndex];
                result[targetIndex] = target with { DiscountGiven = target.DiscountGiven + diff };
            }
        }

        return result;
    }

    private static IReadOnlyList<DiscountItemTypeDto> BuildDiscountItemTypes(
        IReadOnlyList<DiscountItemTypeAggregateRow> rows,
        decimal targetTotal)
    {
        PaymentItemType[] orderedTypes = [PaymentItemType.Membership, PaymentItemType.DailyPass];
        var lookup = rows.ToDictionary(r => r.ItemType);

        var result = new List<DiscountItemTypeDto>(orderedTypes.Length);
        foreach (var itemType in orderedTypes)
        {
            if (lookup.TryGetValue(itemType, out var row))
            {
                result.Add(new DiscountItemTypeDto(itemType.ToString(), row.Items, RoundMoney(row.DiscountGiven)));
            }
            else
            {
                result.Add(new DiscountItemTypeDto(itemType.ToString(), 0, 0m));
            }
        }

        var diff = targetTotal - result.Sum(r => r.DiscountGiven);
        if (diff != 0m)
        {
            var targetIndex = result.FindLastIndex(r => r.Items > 0 || r.DiscountGiven != 0m);
            if (targetIndex < 0)
            {
                targetIndex = result.Count - 1;
            }
            var target = result[targetIndex];
            result[targetIndex] = target with { DiscountGiven = target.DiscountGiven + diff };
        }

        return result;
    }

    private static IReadOnlyList<DiscountChannelDto> BuildDiscountChannels(
        IReadOnlyList<DiscountChannelAggregateRow> rows,
        decimal targetTotal)
    {
        string[] orderedChannels = ["Desk", "Online"];
        var lookup = rows.ToDictionary(r => r.Channel, StringComparer.OrdinalIgnoreCase);

        var result = new List<DiscountChannelDto>(orderedChannels.Length);
        foreach (var channel in orderedChannels)
        {
            if (lookup.TryGetValue(channel, out var row))
            {
                result.Add(new DiscountChannelDto(channel, row.Items, RoundMoney(row.DiscountGiven)));
            }
            else
            {
                result.Add(new DiscountChannelDto(channel, 0, 0m));
            }
        }

        var diff = targetTotal - result.Sum(r => r.DiscountGiven);
        if (diff != 0m)
        {
            var targetIndex = result.FindLastIndex(r => r.Items > 0 || r.DiscountGiven != 0m);
            if (targetIndex < 0)
            {
                targetIndex = result.Count - 1;
            }
            var target = result[targetIndex];
            result[targetIndex] = target with { DiscountGiven = target.DiscountGiven + diff };
        }

        return result;
    }
}

public sealed record ReportResult<T>(T? Value, string? Error)
{
    public static ReportResult<T> Success(T value) => new(value, null);
    public static ReportResult<T> Fail(string error) => new(default, error);
}
