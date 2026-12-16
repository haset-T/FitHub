namespace FitHub.Domain.Entities;

public class StaffAuditLog
{
    public int Id { get; set; }
    public string AdminUserId { get; set; } = string.Empty;
    public string TargetUserId { get; set; } = string.Empty;
    public string TargetUserName { get; set; } = string.Empty;
    public string TargetRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
