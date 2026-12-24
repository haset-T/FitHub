using System.Linq.Expressions;

namespace FitHub.Domain.Entities;

public static class TrainerAssignmentRules
{
    public static Expression<Func<TrainerAssignment, bool>> IsCurrent(DateOnly today) =>
        a => a.EndDate == null
            && a.StartDate <= today
            && (a.PeriodEndDate == null || a.PeriodEndDate >= today);

    public static Expression<Func<TrainerAssignment, bool>> IsUpcoming(DateOnly today) =>
        a => a.EndDate == null
            && a.StartDate > today;

    public static Expression<Func<TrainerAssignment, bool>> OverlapsPeriod(DateOnly startDate, DateOnly endDate) =>
        a => a.EndDate == null
            && a.StartDate <= endDate
            && (a.PeriodEndDate == null || a.PeriodEndDate >= startDate);
}
