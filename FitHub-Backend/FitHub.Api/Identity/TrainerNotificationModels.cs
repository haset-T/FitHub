namespace FitHub.Api.Identity;

public sealed record TrainerNotificationDto(
    int Id,
    string Type,
    string Title,
    string Message,
    int? CustomerRecordId,
    bool CanOpenClient,
    bool IsRead,
    DateTime CreatedAtUtc,
    DateTime? ReadAtUtc);

public sealed record TrainerNotificationUnreadCountDto(int Count);
