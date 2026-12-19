using System.ComponentModel.DataAnnotations;
using FitHub.Domain.Entities;

namespace FitHub.Application.Machines;

public record MachineDto(
    int Id,
    string Name,
    MuscleGroup MuscleGroup,
    string ShortDescription,
    string HowToUseSteps,
    string? YouTubeUrl,
    bool HasUploadedVideo,
    string? VideoContentType,
    long? VideoSizeBytes,
    bool HasImage);

public record AdminMachineDto(
    int Id,
    string Name,
    MuscleGroup MuscleGroup,
    string ShortDescription,
    string HowToUseSteps,
    string? YouTubeUrl,
    bool HasUploadedVideo,
    string? VideoContentType,
    long? VideoSizeBytes,
    bool HasImage,
    string? ImageContentType,
    long? ImageSizeBytes,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public class SaveMachineRequest
{
    [Required(ErrorMessage = "Please enter the machine name.")]
    [StringLength(100, ErrorMessage = "The machine name can have at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a muscle group.")]
    [EnumDataType(typeof(MuscleGroup), ErrorMessage = "Please choose a muscle group.")]
    public MuscleGroup? MuscleGroup { get; set; }

    [Required(ErrorMessage = "Please write a short description.")]
    [StringLength(300, ErrorMessage = "The short description can have at most 300 characters.")]
    public string ShortDescription { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please write how to use this machine.")]
    [StringLength(2000, ErrorMessage = "The steps can have at most 2000 characters.")]
    public string HowToUseSteps { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "The video link can have at most 500 characters.")]
    public string? YouTubeUrl { get; set; }
}

public enum MachineActionStatus
{
    Success,
    NotFound,
    NameTaken,
    InvalidInput,
    PayloadTooLarge
}

public record MachineActionResult<T>(
    MachineActionStatus Status,
    T? Value = default,
    string? ErrorMessage = null);

public record VideoStreamInfo(
    string FullPath,
    string ContentType);

public record ImageStreamInfo(
    string FullPath,
    string ContentType);
