namespace FitHub.Domain.Entities;

public class StaffAuditLog
{
    public int Id { get; set; }
    public string AdminUserId { get; set; } = string.Empty;
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public string TargetUserId { get; set; } = string.Empty;
    public string TargetUserName { get; set; } = string.Empty;
    public string TargetRole { get; set; } = string.Empty;
    public string? TargetType { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
