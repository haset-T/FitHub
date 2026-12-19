using System.Globalization;

namespace FitHub.Application.Reports;

public static class ReportDateRangeHelper
{
    public const int MaxRangeDays = 366;
    public const int DailyGroupingThresholdDays = 31;

    public static DateOnly GetTodayEthiopia() =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    public static (string? Error, DateOnly FromDate, DateOnly ToDate, bool GroupByDay, DateTime FromUtc, DateTime ToEndExclusiveUtc) Resolve(
        string? fromDateRaw,
        string? toDateRaw,
        DateOnly todayEthiopia)
    {
        var hasFrom = !string.IsNullOrWhiteSpace(fromDateRaw);
        var hasTo = !string.IsNullOrWhiteSpace(toDateRaw);

        DateOnly fromDate;
        DateOnly toDate;

        if (!hasFrom && !hasTo)
        {
            fromDate = new DateOnly(todayEthiopia.Year, todayEthiopia.Month, 1);
            toDate = todayEthiopia;
        }
        else if (hasFrom != hasTo)
        {
            return ("Both fromDate and toDate must be provided together.", default, default, false, default, default);
        }
        else
        {
            if (!DateOnly.TryParseExact(fromDateRaw!.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDate))
            {
                return ("Invalid fromDate. Expected yyyy-MM-dd.", default, default, false, default, default);
            }

            if (!DateOnly.TryParseExact(toDateRaw!.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out toDate))
            {
                return ("Invalid toDate. Expected yyyy-MM-dd.", default, default, false, default, default);
            }

            if (fromDate > toDate)
            {
                return ("The start date must be before the end date.", default, default, false, default, default);
            }

            var days = toDate.DayNumber - fromDate.DayNumber + 1;
            if (days > MaxRangeDays)
            {
                return ($"Please choose a range of at most {MaxRangeDays} days.", default, default, false, default, default);
            }
        }

        var totalDays = toDate.DayNumber - fromDate.DayNumber + 1;
        var groupByDay = totalDays <= DailyGroupingThresholdDays;
        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue).AddHours(-3);
        var toEndExclusiveUtc = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3);

        return (null, fromDate, toDate, groupByDay, fromUtc, toEndExclusiveUtc);
    }
}
