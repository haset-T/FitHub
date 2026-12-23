using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

public record FreezeMembershipRequest(
    int Days,
    [MaxLength(300, ErrorMessage = "Reason must be at most 300 characters.")] string? Reason,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    bool ConfirmTrainerNotFrozen = false);

public record FreezeHistoryItemDto(
    int Id,
    DateOnly StartDate,
    int PlannedDays,
    DateOnly EndDate,
    int? ActualDaysUsed,
    DateTime? UnfrozenAtUtc,
    string? Reason,
    bool IsActive,
    DateTime CreatedAtUtc);

public record FreezeMembershipInfoDto(
    int Id,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    string PackageName,
    DateOnly StartDate,
    DateOnly EndDate,
    int FreezeDaysAllowed,
    int FreezeDaysUsed,
    int FreezeDaysRemaining,
    bool IsFrozen,
    int MinFreezeDays,
    int MaxFreezeCount,
    int FreezesUsedCount,
    bool CanFreeze,
    string? CannotFreezeReason,
    FreezeHistoryItemDto? ActiveFreeze,
    IReadOnlyList<FreezeHistoryItemDto> History,
    IReadOnlyList<ScheduledRenewalPreviewDto> ScheduledRenewals);

public record ScheduledRenewalPreviewDto(
    int Id,
    string PackageName,
    DateOnly StartDate,
    DateOnly EndDate);

public record ReceptionFreezeSummaryDto(
    int CurrentlyFrozen,
    int ReturningWithin3Days,
    int StartedThisMonth,
    int UpcomingCount = 0);

public record FrozenMemberItemDto(
    int MembershipId,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    string PackageName,
    DateOnly FreezeStartDate,
    DateOnly FreezeEndDate,
    int PlannedDays,
    int DaysRemaining,
    DateOnly MembershipEndDate,
    string? Reason);

public record UpcomingFreezeItemDto(
    int FreezeId,
    int MembershipId,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    string PackageName,
    DateOnly FreezeStartDate,
    DateOnly FreezeEndDate,
    int PlannedDays,
    DateOnly MembershipEndDate,
    string? Reason);

public record ReceptionFreezesResponseDto(
    ReceptionFreezeSummaryDto Summary,
    IReadOnlyList<FrozenMemberItemDto> FrozenMembers,
    IReadOnlyList<UpcomingFreezeItemDto>? UpcomingFreezes = null);
