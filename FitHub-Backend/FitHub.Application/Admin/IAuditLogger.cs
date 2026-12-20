using FitHub.Domain.Entities;

namespace FitHub.Application.Admin;

public sealed record AuditActor(
    string UserId,
    string Name,
    string Role);

public interface IAuditLogger
{
    StaffAuditLog CreateEntry(
        AuditActor actor,
        string action,
        string targetType,
        string targetId,
        string targetLabel,
        string targetRole = "",
        string? details = null);

    void Add(
        AuditActor actor,
        string action,
        string targetType,
        string targetId,
        string targetLabel,
        string targetRole = "",
        string? details = null);
}
