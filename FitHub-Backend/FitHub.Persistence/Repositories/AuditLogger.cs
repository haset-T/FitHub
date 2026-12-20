using FitHub.Application.Admin;
using FitHub.Domain.Entities;

namespace FitHub.Persistence.Repositories;

public sealed class AuditLogger(FitHubDbContext context) : IAuditLogger
{
    public StaffAuditLog CreateEntry(
        AuditActor actor,
        string action,
        string targetType,
        string targetId,
        string targetLabel,
        string targetRole = "",
        string? details = null)
    {
        return new StaffAuditLog
        {
            AdminUserId = Truncate(actor.UserId, 450),
            ActorName = TruncateNullable(actor.Name, 256),
            ActorRole = TruncateNullable(actor.Role, 50),
            TargetUserId = Truncate(targetId, 450),
            TargetUserName = Truncate(targetLabel, 256),
            TargetRole = Truncate(targetRole, 50),
            TargetType = TruncateNullable(targetType, 50),
            Action = Truncate(action, 50),
            Details = TruncateNullable(details, 500),
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    public void Add(
        AuditActor actor,
        string action,
        string targetType,
        string targetId,
        string targetLabel,
        string targetRole = "",
        string? details = null)
    {
        context.StaffAuditLogs.Add(
            CreateEntry(actor, action, targetType, targetId, targetLabel, targetRole, details));
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string? TruncateNullable(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
