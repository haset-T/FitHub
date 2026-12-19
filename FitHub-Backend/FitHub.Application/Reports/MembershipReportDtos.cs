namespace FitHub.Application.Reports;

public sealed record MembershipReportDto(
    string FromDate,
    string ToDate,
    string TodayEthiopia,
    string GroupBy,
    int NewSold,
    int SoldWithDiscount,
    decimal TotalRevenue,
    int ActiveNow,
    int ScheduledCount,
    int ExpiringIn7Days,
    int ExpiringSoonTotalCount,
    IReadOnlyList<MembershipPeriodDto> ByPeriod,
    IReadOnlyList<MembershipPackageDto> ByPackage,
    IReadOnlyList<MembershipChannelDto> ByChannel,
    IReadOnlyList<ExpiringMembershipDto> ExpiringSoon);

public sealed record MembershipPeriodDto(
    string Period,
    string Label,
    int Count,
    decimal Revenue);

public sealed record MembershipPackageDto(
    string PackageName,
    int Count,
    decimal Revenue);

public sealed record MembershipChannelDto(
    string Channel,
    int Count,
    decimal Revenue);

public sealed record ExpiringMembershipDto(
    string CustomerName,
    string PackageName,
    string EndDate,
    int DaysLeft);
