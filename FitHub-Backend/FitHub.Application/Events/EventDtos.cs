using System.ComponentModel.DataAnnotations;

namespace FitHub.Application.Events;

public record EventDto(
    int Id,
    string Title,
    string Description,
    string? Place,
    string StartsAt,
    string EndsAt,
    string StartDate,
    string StartTime,
    string EndDate,
    string EndTime,
    string Status);

public record AdminEventDto(
    int Id,
    string Title,
    string Description,
    string? Place,
    string StartsAt,
    string EndsAt,
    string StartDate,
    string StartTime,
    string EndDate,
    string EndTime,
    string Status,
    bool CanEdit,
    bool CanCancel,
    bool CanDelete,
    bool IsCancelled,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public class SaveEventRequest
{
    [Required(ErrorMessage = "Please enter the event title.")]
    [StringLength(120, ErrorMessage = "The event title can have at most 120 characters.")]
    public string? Title { get; set; }

    [Required(ErrorMessage = "Please write a short description of the event.")]
    [StringLength(2000, ErrorMessage = "The description can have at most 2000 characters.")]
    public string? Description { get; set; }

    [StringLength(120, ErrorMessage = "The place can have at most 120 characters.")]
    public string? Place { get; set; }

    public string? StartDate { get; set; }
    public string? StartTime { get; set; }
    public string? EndDate { get; set; }
    public string? EndTime { get; set; }
}

public enum EventActionStatus
{
    Success,
    NotFound,
    InvalidInput,
    Conflict
}

public record EventActionResult<T>(
    EventActionStatus Status,
    T? Value = default,
    string? ErrorMessage = null,
    Dictionary<string, string[]>? ValidationErrors = null);
