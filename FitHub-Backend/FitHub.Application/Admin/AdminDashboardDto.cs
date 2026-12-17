namespace FitHub.Application.Admin;

public record AdminDashboardDto(
    int ActiveMembers,
    int NewMembersThisMonth,
    int ExpiringIn7Days,
    int ActiveTrainers,
    decimal RevenueThisMonth,
    int ActiveStaffAccounts,
    decimal? DailyPrice,
    decimal? TrainerFee,
    int ActivePackages,
    int RunningDiscountOffers,
    AdminDashboardAttentionDto Attention,
    IReadOnlyList<ExpiringMembershipDto> ExpiringSoon,
    IReadOnlyList<RecentStaffActivityDto> RecentActivity);

public record AdminDashboardAttentionDto(
    int TrainerAccountsWithNoProfile,
    int TrainersWithNoShifts,
    int DeactivatedStaffAccounts);

public record ExpiringMembershipDto(
    string CustomerFullName,
    string PackageName,
    DateOnly EndDate);

public record RecentStaffActivityDto(
    string Action,
    string TargetUserName,
    string TargetRole,
    string AdminUserName,
    DateTime CreatedAtUtc);
