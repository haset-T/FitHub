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
    IReadOnlyList<ReceptionTrainerShiftDto> Shifts);
