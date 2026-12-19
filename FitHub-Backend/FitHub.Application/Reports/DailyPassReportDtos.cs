namespace FitHub.Application.Reports;

public sealed record DailyPassReportDto(
    string FromDate,
    string ToDate,
    string TodayEthiopia,
    string GroupBy,
    int PassesSold,
    decimal TotalRevenue,
    int SoldWithDiscount,
    decimal AveragePerPass,
    int ValidToday,
    int UpcomingPasses,
    int UpcomingPassesTotalCount,
    IReadOnlyList<DailyPassPeriodDto> ByPeriod,
    IReadOnlyList<DailyPassChannelDto> ByChannel,
    IReadOnlyList<DailyPassWeekdayDto> ByWeekday,
    IReadOnlyList<UpcomingDailyPassDto> UpcomingPassesList);

public sealed record DailyPassPeriodDto(
    string Period,
    string Label,
    int Count,
    decimal Revenue);

public sealed record DailyPassChannelDto(
    string Channel,
    int Count,
    decimal Revenue);

public sealed record DailyPassWeekdayDto(
    string Weekday,
    int Count,
    decimal Revenue);

public sealed record UpcomingDailyPassDto(
    string CustomerName,
    string PassDate,
    string Channel,
    int DaysFromToday);
