using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using FitHub.Domain.Entities;

namespace FitHub.Api.Identity;

public sealed class StrictStringEnumConverter()
    : JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false);

public record CreateTrainerProfileRequest(
    [Required(ErrorMessage = "UserId is required.")] string UserId,
    [property: JsonConverter(typeof(StrictStringEnumConverter))] Gender Gender,
    [Range(0, 60, ErrorMessage = "Years of experience must be between 0 and 60.")] int YearsOfExperience,
    [Required(ErrorMessage = "Certification is required.")]
    [MaxLength(200, ErrorMessage = "Certification must be at most 200 characters.")] string Certification,
    [Required(ErrorMessage = "Bio is required.")]
    [MaxLength(500, ErrorMessage = "Bio must be at most 500 characters.")] string Bio,
    [MaxLength(500, ErrorMessage = "PhotoUrl must be at most 500 characters.")] string? PhotoUrl);

public record UpdateTrainerProfileRequest(
    [property: JsonConverter(typeof(StrictStringEnumConverter))] Gender Gender,
    [Range(0, 60, ErrorMessage = "Years of experience must be between 0 and 60.")] int YearsOfExperience,
    [Required(ErrorMessage = "Certification is required.")]
    [MaxLength(200, ErrorMessage = "Certification must be at most 200 characters.")] string Certification,
    [Required(ErrorMessage = "Bio is required.")]
    [MaxLength(500, ErrorMessage = "Bio must be at most 500 characters.")] string Bio,
    [MaxLength(500, ErrorMessage = "PhotoUrl must be at most 500 characters.")] string? PhotoUrl);

public record TrainerShiftInput(
    [property: JsonConverter(typeof(StrictStringEnumConverter))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

public record SetTrainerShiftsRequest(
    [Required] List<TrainerShiftInput> Shifts);

public record SetTrainerFeeRequest(
    [Range(0.01, 1000000, ErrorMessage = "Monthly fee must be greater than 0.")] decimal Price);

public record TrainerFeeDto(decimal Price);

public record TrainerShiftDto(
    int Id,
    [property: JsonConverter(typeof(StrictStringEnumConverter))] DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

public record PublicTrainerDto(
    int Id,
    string FullName,
    [property: JsonConverter(typeof(StrictStringEnumConverter))] Gender Gender,
    int YearsOfExperience,
    string Certification,
    string Bio,
    string? PhotoUrl,
    IReadOnlyList<TrainerShiftDto> Shifts,
    bool IsFull = false,
    decimal MonthlyFee = 0m);

public record AdminTrainerDto(
    int Id,
    string UserId,
    string FullName,
    [property: JsonConverter(typeof(StrictStringEnumConverter))] Gender Gender,
    int YearsOfExperience,
    string Certification,
    string Bio,
    string? PhotoUrl,
    bool IsActive,
    bool StaffAccountActive,
    IReadOnlyList<TrainerShiftDto> Shifts,
    string? FitnessPhotoUrl = null,
    bool HasPendingPhoto = false,
    bool HasPendingFitnessPhoto = false);
