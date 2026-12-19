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
}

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
