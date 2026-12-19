namespace FitHub.Application.Reports;

public sealed record RevenueReportDto(
    string FromDate,
    string ToDate,
    string TodayEthiopia,
    string GroupBy,
    decimal TotalRevenue,
    int PaidCount,
    decimal AveragePayment,
    NeedsReviewSummaryDto NeedsReview,
    DiscountSummaryDto DiscountsGiven,
    IReadOnlyList<RevenuePeriodDto> ByPeriod,
    IReadOnlyList<RevenueMethodDto> ByMethod,
    IReadOnlyList<RevenueItemTypeDto> ByItemType);

public sealed record NeedsReviewSummaryDto(
    int Count,
    decimal Amount);

public sealed record DiscountSummaryDto(
    decimal Amount,
    int ItemCount);

public sealed record RevenuePeriodDto(
    string Period,
    string Label,
    decimal Revenue,
    int Count);

public sealed record RevenueMethodDto(
    string Method,
    decimal Revenue,
    int Count);

/// <summary>
/// For Membership and DailyPass, Count is the number of line items.
/// For Other (payments without items or residual difference), Count is the number of payments.
/// </summary>
public sealed record RevenueItemTypeDto(
    string ItemType,
    string CountType,
    decimal Revenue,
    int Count);
