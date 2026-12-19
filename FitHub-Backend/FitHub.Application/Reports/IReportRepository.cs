using FitHub.Domain.Entities;

namespace FitHub.Application.Reports;

public interface IReportRepository
{
    Task<RevenueRawAggregation> GetRevenueAggregationAsync(
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken);

    Task<MembershipRawAggregation> GetMembershipAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken);

    Task<DailyPassRawAggregation> GetDailyPassAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken);

    Task<DiscountRawAggregation> GetDiscountAggregationAsync(
        DateOnly todayEthiopia,
        DateTime fromUtc,
        DateTime toEndExclusiveUtc,
        bool groupByDay,
        CancellationToken cancellationToken);
}

public sealed record DiscountRawAggregation(
    int DiscountedItems,
    int PaymentsWithDiscount,
    decimal TotalDiscountGiven,
    decimal RevenueFromDiscounted,
    decimal TotalOriginalAmount,
    int RunningOffers,
    int UpcomingOffers,
    int OffersTotalCount,
    IReadOnlyList<PeriodAggregateRow> PeriodRows,
    IReadOnlyList<DiscountOfferAggregateRow> OfferRows,
    IReadOnlyList<DiscountItemTypeAggregateRow> ItemTypeRows,
    IReadOnlyList<DiscountChannelAggregateRow> ChannelRows,
    IReadOnlyList<DiscountOfferRawRow> OffersListRows);

public sealed record DiscountOfferAggregateRow(
    int? OfferId,
    string OfferName,
    int Items,
    decimal DiscountGiven,
    decimal Revenue);

public sealed record DiscountItemTypeAggregateRow(
    PaymentItemType ItemType,
    int Items,
    decimal DiscountGiven);

public sealed record DiscountChannelAggregateRow(
    string Channel,
    int Items,
    decimal DiscountGiven);

public sealed record DiscountOfferRawRow(
    int Id,
    string Name,
    string PackageName,
    decimal DiscountPercent,
    DateOnly StartDate,
    DateOnly EndDate,
    int ItemsInRange,
    decimal DiscountGivenInRange);

public sealed record DailyPassRawAggregation(
    int PassesSold,
    decimal TotalRevenue,
    int SoldWithDiscount,
    int ValidToday,
    int UpcomingPasses,
    int UpcomingPassesTotalCount,
    IReadOnlyList<PeriodAggregateRow> PeriodRows,
    IReadOnlyList<DailyPassChannelAggregateRow> ChannelRows,
    IReadOnlyList<DailyPassWeekdayAggregateRow> WeekdayRows,
    IReadOnlyList<UpcomingDailyPassRawRow> UpcomingPassesRows);

public sealed record DailyPassChannelAggregateRow(
    string Channel,
    int Count,
    decimal Revenue);

public sealed record DailyPassWeekdayAggregateRow(
    DayOfWeek Weekday,
    int Count,
    decimal Revenue);

public sealed record UpcomingDailyPassRawRow(
    string CustomerName,
    DateOnly PassDate,
    string Channel);

public sealed record MembershipRawAggregation(
    int NewSold,
    int SoldWithDiscount,
    decimal TotalRevenue,
    int ActiveNow,
    int ScheduledCount,
    int ExpiringIn7Days,
    int ExpiringSoonTotalCount,
    IReadOnlyList<PeriodAggregateRow> PeriodRows,
    IReadOnlyList<MembershipPackageAggregateRow> PackageRows,
    IReadOnlyList<MembershipChannelAggregateRow> ChannelRows,
    IReadOnlyList<ExpiringMembershipRawRow> ExpiringSoonRows);

public sealed record MembershipPackageAggregateRow(
    int MembershipPackageId,
    string PackageName,
    int Count,
    decimal Revenue);

public sealed record MembershipChannelAggregateRow(
    string Channel,
    int Count,
    decimal Revenue);

public sealed record ExpiringMembershipRawRow(
    string CustomerName,
    string PackageName,
    DateOnly EndDate);

public sealed record RevenueRawAggregation(
    decimal TotalRevenue,
    int PaidCount,
    int NeedsReviewCount,
    decimal NeedsReviewAmount,
    decimal DiscountsGivenAmount,
    int DiscountsGivenItemCount,
    IReadOnlyList<PeriodAggregateRow> PeriodRows,
    IReadOnlyList<MethodAggregateRow> MethodRows,
    IReadOnlyList<ItemTypeAggregateRow> ItemTypeRows,
    decimal OtherRevenue,
    int OtherPaymentsCount);

public sealed record PeriodAggregateRow(
    int Year,
    int Month,
    int? Day,
    decimal Revenue,
    int Count);

public sealed record MethodAggregateRow(
    PaymentMethod Method,
    decimal Revenue,
    int Count);

public sealed record ItemTypeAggregateRow(
    PaymentItemType ItemType,
    decimal Revenue,
    int ItemCount);
