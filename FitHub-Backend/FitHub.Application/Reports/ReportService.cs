using System.Globalization;
using FitHub.Domain.Entities;

namespace FitHub.Application.Reports;

public sealed class ReportService(IReportRepository repository)
{
    private const int MaxRangeDays = 366;
    private const int DailyGroupingThresholdDays = 31;

    public async Task<ReportResult<RevenueReportDto>> GetRevenueReportAsync(
        string? fromDateRaw,
        string? toDateRaw,
        CancellationToken cancellationToken)
    {
        var todayEthiopia = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var rangeResult = ResolveDateRange(fromDateRaw, toDateRaw, todayEthiopia);
        if (rangeResult.Error is not null)
        {
            return ReportResult<RevenueReportDto>.Fail(rangeResult.Error);
        }

        var (fromDate, toDate) = rangeResult.Range;
        var totalDays = toDate.DayNumber - fromDate.DayNumber + 1;
        var groupByDay = totalDays <= DailyGroupingThresholdDays;

        // Ethiopia is UTC+3: convert Ethiopia calendar day boundaries to UTC for SQL filtering.
        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var toEndExclusiveUtc = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);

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

    private static (string? Error, (DateOnly From, DateOnly To) Range) ResolveDateRange(
        string? fromDateRaw,
        string? toDateRaw,
        DateOnly todayEthiopia)
    {
        var hasFrom = !string.IsNullOrWhiteSpace(fromDateRaw);
        var hasTo = !string.IsNullOrWhiteSpace(toDateRaw);

        if (!hasFrom && !hasTo)
        {
            var firstOfMonth = new DateOnly(todayEthiopia.Year, todayEthiopia.Month, 1);
            return (null, (firstOfMonth, todayEthiopia));
        }

        if (hasFrom != hasTo)
        {
            return ("Both fromDate and toDate must be provided together.", default);
        }

        if (!DateOnly.TryParseExact(fromDateRaw!.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate))
        {
            return ("Invalid fromDate. Expected yyyy-MM-dd.", default);
        }

        if (!DateOnly.TryParseExact(toDateRaw!.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate))
        {
            return ("Invalid toDate. Expected yyyy-MM-dd.", default);
        }

        if (fromDate > toDate)
        {
            return ("The start date must be before the end date.", default);
        }

        var days = toDate.DayNumber - fromDate.DayNumber + 1;
        if (days > MaxRangeDays)
        {
            return ($"Please choose a range of at most {MaxRangeDays} days.", default);
        }

        return (null, (fromDate, toDate));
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
}

public sealed record ReportResult<T>(T? Value, string? Error)
{
    public static ReportResult<T> Success(T value) => new(value, null);
    public static ReportResult<T> Fail(string error) => new(default, error);
}
