using FitHub.Application.Admin;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public sealed class AdminAuditLogRepository(FitHubDbContext context) : IAdminAuditLogRepository
{
    private const string LegacyActorRole = "Admin";
    private const string LegacyTargetType = "Staff account";

    public async Task<RawAuditLogPageData> GetAuditLogsAsync(
        AdminAuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var baseQuery = BuildFilteredQuery(query);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var activeStaff = await baseQuery
            .Select(x => x.Log.AdminUserId)
            .Distinct()
            .CountAsync(cancellationToken);

        var byAction = await baseQuery
            .GroupBy(x => x.Log.Action)
            .Select(g => new RawAuditActionCount(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(x => x.Log.CreatedAtUtc)
            .ThenByDescending(x => x.Log.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new RawAuditLogRow(
                x.Log.Id,
                x.Log.CreatedAtUtc,
                x.Log.AdminUserId,
                x.Log.ActorName,
                x.ActorFullName,
                x.ActorUserName,
                x.EffectiveActorRole,
                x.Log.Action,
                x.EffectiveTargetType,
                x.Log.TargetUserId,
                x.Log.TargetUserName,
                x.Log.TargetRole,
                x.Log.Details))
            .ToListAsync(cancellationToken);

        var availableActions = await context.StaffAuditLogs
            .AsNoTracking()
            .Select(l => l.Action)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync(cancellationToken);

        var availableRoles = await context.StaffAuditLogs
            .AsNoTracking()
            .Select(l => l.ActorRole ?? LegacyActorRole)
            .Distinct()
            .OrderBy(r => r)
            .ToListAsync(cancellationToken);

        var availableTargetTypes = await context.StaffAuditLogs
            .AsNoTracking()
            .Select(l => l.TargetType ?? LegacyTargetType)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync(cancellationToken);

        var rawStaff = await (
            from log in context.StaffAuditLogs.AsNoTracking()
            join actor in context.Users.AsNoTracking() on log.AdminUserId equals actor.Id into actorGroup
            from actor in actorGroup.DefaultIfEmpty()
            select new
            {
                log.AdminUserId,
                ActorNameSnapshot = log.ActorName,
                ActorRole = log.ActorRole ?? LegacyActorRole,
                FullName = actor != null ? (actor.FullName ?? string.Empty) : string.Empty,
                UserName = actor != null ? (actor.UserName ?? string.Empty) : string.Empty
            })
            .ToListAsync(cancellationToken);

        var availableStaff = rawStaff
            .GroupBy(s => s.AdminUserId, StringComparer.Ordinal)
            .Select(g =>
            {
                var first = g.OrderByDescending(x => !string.IsNullOrWhiteSpace(x.ActorNameSnapshot)).First();
                var name = !string.IsNullOrWhiteSpace(first.ActorNameSnapshot)
                    ? first.ActorNameSnapshot!.Trim()
                    : !string.IsNullOrWhiteSpace(first.FullName)
                        ? first.FullName.Trim()
                        : !string.IsNullOrWhiteSpace(first.UserName)
                            ? first.UserName.Trim()
                            : "Unknown user";
                return new AdminAuditLogActorOptionDto(g.Key, name, first.ActorRole);
            })
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Id, StringComparer.Ordinal)
            .ToList();

        return new RawAuditLogPageData(
            totalCount,
            activeStaff,
            byAction,
            items,
            availableActions,
            availableStaff,
            availableRoles,
            availableTargetTypes);
    }

    public async Task<(int TotalCount, IReadOnlyList<RawAuditLogRow> Items)> GetAuditLogsForExportAsync(
        AdminAuditLogQuery query,
        int maxRows,
        CancellationToken cancellationToken)
    {
        var baseQuery = BuildFilteredQuery(query);
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(x => x.Log.CreatedAtUtc)
            .ThenByDescending(x => x.Log.Id)
            .Take(maxRows)
            .Select(x => new RawAuditLogRow(
                x.Log.Id,
                x.Log.CreatedAtUtc,
                x.Log.AdminUserId,
                x.Log.ActorName,
                x.ActorFullName,
                x.ActorUserName,
                x.EffectiveActorRole,
                x.Log.Action,
                x.EffectiveTargetType,
                x.Log.TargetUserId,
                x.Log.TargetUserName,
                x.Log.TargetRole,
                x.Log.Details))
            .ToListAsync(cancellationToken);

        return (totalCount, items);
    }

    private IQueryable<JoinedAuditRow> BuildFilteredQuery(AdminAuditLogQuery query)
    {
        var q =
            from log in context.StaffAuditLogs.AsNoTracking()
            join actor in context.Users.AsNoTracking() on log.AdminUserId equals actor.Id into actorGroup
            from actor in actorGroup.DefaultIfEmpty()
            where log.CreatedAtUtc >= query.FromUtc && log.CreatedAtUtc < query.ToEndExclusiveUtc
            select new JoinedAuditRow
            {
                Log = log,
                EffectiveActorRole = log.ActorRole ?? LegacyActorRole,
                EffectiveTargetType = log.TargetType ?? LegacyTargetType,
                ActorFullName = actor != null ? (actor.FullName ?? string.Empty) : string.Empty,
                ActorUserName = actor != null ? (actor.UserName ?? string.Empty) : string.Empty
            };

        if (!string.IsNullOrEmpty(query.Action))
        {
            var action = query.Action;
            q = q.Where(x => x.Log.Action == action);
        }

        if (!string.IsNullOrEmpty(query.ActorUserId))
        {
            var actorId = query.ActorUserId;
            q = q.Where(x => x.Log.AdminUserId == actorId);
        }

        if (!string.IsNullOrEmpty(query.ActorRole))
        {
            var role = query.ActorRole;
            q = q.Where(x => (x.Log.ActorRole ?? LegacyActorRole) == role);
        }

        if (!string.IsNullOrEmpty(query.TargetType))
        {
            var targetType = query.TargetType;
            q = q.Where(x => (x.Log.TargetType ?? LegacyTargetType) == targetType);
        }

        if (!string.IsNullOrEmpty(query.Search))
        {
            var pattern = $"%{query.Search}%";
            q = q.Where(x =>
                (x.Log.ActorName != null && EF.Functions.Like(x.Log.ActorName, pattern)) ||
                EF.Functions.Like(x.ActorFullName, pattern) ||
                EF.Functions.Like(x.ActorUserName, pattern) ||
                EF.Functions.Like(x.Log.TargetUserId, pattern) ||
                EF.Functions.Like(x.Log.TargetUserName, pattern) ||
                EF.Functions.Like(x.Log.TargetRole, pattern) ||
                (x.Log.Details != null && EF.Functions.Like(x.Log.Details, pattern)));
        }

        return q;
    }

    private sealed class JoinedAuditRow
    {
        public required FitHub.Domain.Entities.StaffAuditLog Log { get; init; }
        public required string EffectiveActorRole { get; init; }
        public required string EffectiveTargetType { get; init; }
        public required string ActorFullName { get; init; }
        public required string ActorUserName { get; init; }
    }
}
