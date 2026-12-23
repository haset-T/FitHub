using FitHub.Domain.Entities;

namespace FitHub.Api.Identity;

public sealed record CheckInFreezePreviewDto(
    int FreezeId,
    DateOnly FreezeStartDate,
    DateOnly FreezeEndDate,
    int PlannedDays,
    int ActualDaysFrozen,
    int MinFreezeDays,
    bool StartedToday,
    bool IsEarlyEnd,
    int DaysChargedToBalance,
    int DaysExtended,
    DateOnly CurrentMembershipEndDate,
    DateOnly NewMembershipEndDate);

public sealed record CheckInLookupItemDto(
    int CustomerRecordId,
    string FullName,
    string Phone,
    string Status,
    string Reason,
    string? SourceType,
    string? PackageName,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int? DaysLeft,
    string? TrainerName,
    bool HasActiveTrainer,
    int? ExistingCheckInId,
    DateTime? ExistingCheckInAtUtc,
    CheckInFreezePreviewDto? FreezePreview);

public sealed record CheckInLookupResponseDto(
    DateOnly Today,
    IReadOnlyList<CheckInLookupItemDto> Items);

public sealed record CreateCheckInRequest(
    int CustomerRecordId,
    CheckInMethod Method = CheckInMethod.Manual,
    bool EndFreezeConfirmed = false);

public sealed record UndoCheckInRequest(
    string? Reason = null);

public sealed record CheckInItemDto(
    int Id,
    int CustomerRecordId,
    string FullName,
    string Phone,
    DateOnly CheckInDate,
    DateTime CheckedInAtUtc,
    string SourceType,
    string? PackageName,
    string Method,
    bool IsTrainingSession,
    string? TrainerName,
    string CheckedInByUserId,
    string CheckedInByName,
    bool CanUndo);

public sealed record CheckInTodayResponseDto(
    DateOnly Today,
    int TotalCount,
    IReadOnlyList<CheckInItemDto> Items);

public sealed record CheckInTodayCountDto(
    DateOnly Today,
    int Count);

public sealed record CreateCheckInResponseDto(
    CheckInItemDto CheckIn,
    int TodayCount,
    bool FreezeEnded,
    CheckInFreezePreviewDto? FreezeSummary);
