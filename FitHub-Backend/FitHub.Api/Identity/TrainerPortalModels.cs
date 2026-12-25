using System.ComponentModel.DataAnnotations;

namespace FitHub.Api.Identity;

public record TrainerPortalProfileDto(
    int Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string Specialty,
    int YearsOfExperience,
    string Bio,
    string? PhotoUrl,
    bool IsActive,
    IReadOnlyList<TrainerShiftDto> Shifts,
    string? FitnessPhotoUrl = null,
    string? PendingPhotoStatus = null,
    string? PendingFitnessPhotoStatus = null,
    bool HasPendingPhoto = false,
    bool HasPendingFitnessPhoto = false);

public record TrainerCheckedInTodayDto(
    int CustomerRecordId,
    string FullName,
    DateTime CheckedInAtUtc);

public record TrainerRadarSummaryDto(
    int FrozenCount,
    int NeedsAttentionCount,
    int EndingSoonCount,
    int OnTrackCount);

public record TrainerDashboardDto(
    int AssignedClientCount,
    int UpcomingClientCount,
    int CheckedInTodayCount,
    IReadOnlyList<TrainerCheckedInTodayDto> CheckedInToday,
    TrainerRadarSummaryDto RadarSummary);

public record TrainerClientSummaryDto(
    int CustomerRecordId,
    string FullName,
    string Phone,
    string MembershipStatus,
    DateOnly? MembershipEndDate,
    int? DaysLeft,
    string RadarStatus,
    bool EndingSoon,
    DateOnly? FrozenReturnDate,
    DateOnly? LastCheckInDate,
    int? DaysSinceLastCheckIn,
    bool Contacted,
    DateTime? LastFollowUpAtUtc,
    string? LastFollowUpNote,
    DateOnly? TrainerPeriodEndDate = null,
    int? TrainerDaysLeft = null,
    DateOnly? FrozenStartDate = null);

public record TrainerClientCheckInDto(
    int Id,
    DateOnly CheckInDate,
    DateTime CheckedInAtUtc,
    string SourceType,
    string Method,
    bool IsTrainingSession);

public record TrainerFollowUpDto(
    int Id,
    string Note,
    DateTime FollowedUpAtUtc);

public record TrainerClientDetailDto(
    TrainerClientSummaryDto Client,
    DateOnly AssignedStartDate,
    string? AssignmentNote,
    IReadOnlyList<TrainerClientCheckInDto> CheckInHistory,
    IReadOnlyList<TrainerFollowUpDto> FollowUps);

public record TrainerRadarResponseDto(
    TrainerRadarSummaryDto Summary,
    IReadOnlyList<TrainerClientSummaryDto> Frozen,
    IReadOnlyList<TrainerClientSummaryDto> NeedsAttention,
    IReadOnlyList<TrainerClientSummaryDto> EndingSoon,
    IReadOnlyList<TrainerClientSummaryDto> OnTrack);

public record CreateTrainerFollowUpRequest(
    [Required(ErrorMessage = "Note is required.")]
    [MaxLength(500, ErrorMessage = "Note must be at most 500 characters.")] string Note);
