namespace FitHub.Application.Reports;

public sealed record DiscountReportDto(
    string FromDate,
    string ToDate,
    string TodayEthiopia,
    string GroupBy,
    int DiscountedItems,
    int PaymentsWithDiscount,
    decimal TotalDiscountGiven,
    decimal RevenueFromDiscounted,
    decimal AverageDiscountPercent,
    decimal DiscountShareOfRevenue,
    int RunningOffers,
    int UpcomingOffers,
    int OffersTotalCount,
    IReadOnlyList<DiscountPeriodDto> ByPeriod,
    IReadOnlyList<DiscountOfferBreakdownDto> ByOffer,
    IReadOnlyList<DiscountItemTypeDto> ByItemType,
    IReadOnlyList<DiscountChannelDto> ByChannel,
    IReadOnlyList<DiscountOfferListItemDto> OffersList);

public sealed record DiscountPeriodDto(
    string Period,
    string Label,
    int Items,
    decimal DiscountGiven);

public sealed record DiscountOfferBreakdownDto(
    int? OfferId,
    string OfferName,
    int Items,
    decimal DiscountGiven,
    decimal Revenue);

public sealed record DiscountItemTypeDto(
    string ItemType,
    int Items,
    decimal DiscountGiven);

public sealed record DiscountChannelDto(
    string Channel,
    int Items,
    decimal DiscountGiven);

public sealed record DiscountOfferListItemDto(
    int Id,
    string Name,
    string PackageName,
    decimal DiscountPercent,
    string StartDate,
    string EndDate,
    string Status,
    int ItemsInRange,
    decimal DiscountGivenInRange);
