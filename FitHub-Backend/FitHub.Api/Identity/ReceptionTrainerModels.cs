using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FitHub.Api.Identity;

public record ReceptionTrainerShiftDto(
    int Id,
    [property: JsonConverter(typeof(StrictStringEnumConverter))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

public record ReceptionTrainerDto(
    int Id,
    string FullName,
    string Certification,
    int YearsOfExperience,
    string? PhotoUrl,
    bool IsActive,
    string? PhoneNumber,
    IReadOnlyList<ReceptionTrainerShiftDto> Shifts,
    int ActiveClientCount = 0,
    string? Gender = null,
    int UpcomingClientCount = 0,
    int MaxClients = FitHub.Domain.Entities.TrainerProfile.MaxClientsPerTrainer,
    int BusyThreshold = FitHub.Domain.Entities.TrainerProfile.BusyClientWarningThreshold,
    int MaxStartDaysAhead = FitHub.Domain.Entities.TrainerProfile.MaxStartDaysAhead);

public record AssignTrainerRequest(
    int CustomerRecordId,
    int TrainerProfileId,
    [MaxLength(300, ErrorMessage = "Note must be at most 300 characters.")] string? Note,
    DateOnly? StartDate = null,
    bool ConfirmMembershipEndsBeforePeriod = false);

public record ChangeTrainerRequest(
    int TrainerProfileId,
    [MaxLength(300, ErrorMessage = "Note must be at most 300 characters.")] string? Note,
    DateOnly? StartDate = null);

public record ReceptionTrainerAssignmentDto(
    int Id,
    int CustomerRecordId,
    string CustomerFullName,
    int TrainerProfileId,
    string TrainerFullName,
    string TrainerSpecialty,
    bool TrainerIsActive,
    DateOnly StartDate,
    DateOnly? EndDate,
    string? Note,
    DateOnly? PeriodEndDate = null);
