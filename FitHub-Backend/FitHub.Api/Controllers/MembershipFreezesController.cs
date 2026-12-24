using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
public class MembershipFreezesController(FitHubDbContext dbContext) : ControllerBase
{
    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("api/reception/freezes")]
    public async Task<ActionResult<ReceptionFreezesResponseDto>> GetReceptionFreezes(
        [FromQuery] string? search,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var returningCutoff = today.AddDays(3);
        var safeLimit = Math.Clamp(limit, 1, 100);
        var trimmedSearch = search?.Trim().ToLowerInvariant();

        // Summary across ALL active freezes (not filtered by search)
        var currentlyFrozen = await dbContext.MembershipFreezes
            .AsNoTracking()
            .CountAsync(f => f.UnfrozenAtUtc == null && f.StartDate <= today && today < f.EndDate, cancellationToken);

        var returningWithin3Days = await dbContext.MembershipFreezes
            .AsNoTracking()
            .CountAsync(f => f.UnfrozenAtUtc == null && f.StartDate <= today && today < f.EndDate && f.EndDate <= returningCutoff, cancellationToken);

        var startedThisMonth = await dbContext.MembershipFreezes
            .AsNoTracking()
            .CountAsync(f => f.StartDate >= monthStart && f.StartDate <= today, cancellationToken);

        var upcomingCount = await dbContext.MembershipFreezes
            .AsNoTracking()
            .CountAsync(f => f.UnfrozenAtUtc == null && f.StartDate > today, cancellationToken);

        var listQuery =
            from f in dbContext.MembershipFreezes.AsNoTracking()
            join m in dbContext.CustomerMemberships.AsNoTracking() on f.CustomerMembershipId equals m.Id
            join c in dbContext.CustomerRecords.AsNoTracking() on m.CustomerRecordId equals c.Id
            join p in dbContext.MembershipPackages.AsNoTracking() on m.MembershipPackageId equals p.Id
            where f.UnfrozenAtUtc == null && f.StartDate <= today && today < f.EndDate
            select new
            {
                MembershipId = m.Id,
                CustomerRecordId = c.Id,
                c.FullName,
                c.Phone,
                PackageName = p.Name,
                FreezeStartDate = f.StartDate,
                FreezeEndDate = f.EndDate,
                f.PlannedDays,
                MembershipEndDate = m.EndDate,
                f.Reason
            };

        if (!string.IsNullOrEmpty(trimmedSearch))
        {
            listQuery = listQuery.Where(x =>
                x.FullName.ToLower().Contains(trimmedSearch) ||
                x.Phone.ToLower().Contains(trimmedSearch));
        }

        var rows = await listQuery
            .OrderBy(x => x.FreezeEndDate)
            .ThenBy(x => x.FullName)
            .Take(safeLimit)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(x => new FrozenMemberItemDto(
                x.MembershipId,
                x.CustomerRecordId,
                x.FullName,
                x.Phone,
                x.PackageName,
                x.FreezeStartDate,
                x.FreezeEndDate,
                x.PlannedDays,
                Math.Max(0, x.FreezeEndDate.DayNumber - today.DayNumber),
                x.MembershipEndDate,
                x.Reason))
            .ToList();

        var upcomingQuery =
            from f in dbContext.MembershipFreezes.AsNoTracking()
            join m in dbContext.CustomerMemberships.AsNoTracking() on f.CustomerMembershipId equals m.Id
            join c in dbContext.CustomerRecords.AsNoTracking() on m.CustomerRecordId equals c.Id
            join p in dbContext.MembershipPackages.AsNoTracking() on m.MembershipPackageId equals p.Id
            where f.UnfrozenAtUtc == null && f.StartDate > today
            select new
            {
                FreezeId = f.Id,
                MembershipId = m.Id,
                CustomerRecordId = c.Id,
                c.FullName,
                c.Phone,
                PackageName = p.Name,
                FreezeStartDate = f.StartDate,
                FreezeEndDate = f.EndDate,
                f.PlannedDays,
                MembershipEndDate = m.EndDate,
                f.Reason
            };

        if (!string.IsNullOrEmpty(trimmedSearch))
        {
            upcomingQuery = upcomingQuery.Where(x =>
                x.FullName.ToLower().Contains(trimmedSearch) ||
                x.Phone.ToLower().Contains(trimmedSearch));
        }

        var upcomingRows = await upcomingQuery
            .OrderBy(x => x.FreezeStartDate)
            .ThenBy(x => x.FullName)
            .Take(safeLimit)
            .ToListAsync(cancellationToken);

        var upcomingItems = upcomingRows
            .Select(x => new UpcomingFreezeItemDto(
                x.FreezeId,
                x.MembershipId,
                x.CustomerRecordId,
                x.FullName,
                x.Phone,
                x.PackageName,
                x.FreezeStartDate,
                x.FreezeEndDate,
                x.PlannedDays,
                x.MembershipEndDate,
                x.Reason))
            .ToList();

        return Ok(new ReceptionFreezesResponseDto(
            new ReceptionFreezeSummaryDto(currentlyFrozen, returningWithin3Days, startedThisMonth, upcomingCount),
            items,
            upcomingItems));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("api/reception/customers/{customerId:int}/freeze-summary")]
    public async Task<ActionResult<FreezeMembershipInfoDto>> GetCustomerFreezeSummary(
        int customerId,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var customerExists = await dbContext.CustomerRecords
            .AsNoTracking()
            .AnyAsync(c => c.Id == customerId, cancellationToken);
        if (!customerExists)
        {
            return Problem(detail: "Customer not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var membership = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .Where(m => m.CustomerRecordId == customerId
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (membership is null)
        {
            return NoContent();
        }

        return Ok(await BuildFreezeInfoAsync(membership, today, cancellationToken));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/memberships/{membershipId:int}/freeze")]
    public Task<ActionResult<FreezeMembershipInfoDto>> ReceptionFreeze(
        int membershipId,
        FreezeMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Task.FromResult<ActionResult<FreezeMembershipInfoDto>>(Unauthorized());
        }

        return FreezeCoreAsync(membershipId, null, request, actorId, Roles.Receptionist, cancellationToken);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/memberships/{membershipId:int}/unfreeze")]
    public Task<ActionResult<FreezeMembershipInfoDto>> ReceptionUnfreeze(
        int membershipId,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Task.FromResult<ActionResult<FreezeMembershipInfoDto>>(Unauthorized());
        }

        return UnfreezeCoreAsync(membershipId, null, actorId, Roles.Receptionist, cancellationToken);
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/freezes/{freezeId:int}/cancel")]
    public Task<ActionResult<FreezeMembershipInfoDto>> ReceptionCancelFreeze(
        int freezeId,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Task.FromResult<ActionResult<FreezeMembershipInfoDto>>(Unauthorized());
        }

        return CancelFreezeByIdAsync(freezeId, null, actorId, Roles.Receptionist, cancellationToken);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpGet("api/my/membership/freeze")]
    public async Task<ActionResult<FreezeMembershipInfoDto>> GetMyFreeze(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customerId = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerId is null)
        {
            return NoContent();
        }

        var today = DiscountOfferService.TodayEthiopia();
        var membership = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .Where(m => m.CustomerRecordId == customerId.Value
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (membership is null)
        {
            return NoContent();
        }

        return Ok(await BuildFreezeInfoAsync(membership, today, cancellationToken));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/my/membership/freeze")]
    public async Task<ActionResult<FreezeMembershipInfoDto>> MyFreeze(
        FreezeMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customerId = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var membershipId = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.CustomerRecordId == customerId.Value
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .Select(m => (int?)m.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (membershipId is null)
        {
            return Problem(detail: "Only active memberships can be frozen.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await FreezeCoreAsync(membershipId.Value, customerId.Value, request, userId, Roles.Customer, cancellationToken);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/my/membership/unfreeze")]
    public async Task<ActionResult<FreezeMembershipInfoDto>> MyUnfreeze(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customerId = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var membershipId = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Where(m => m.CustomerRecordId == customerId.Value
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .Select(m => (int?)m.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (membershipId is null)
        {
            return Problem(detail: "This membership is not currently frozen.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await UnfreezeCoreAsync(membershipId.Value, customerId.Value, userId, Roles.Customer, cancellationToken);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/my/membership/freezes/{freezeId:int}/cancel")]
    public async Task<ActionResult<FreezeMembershipInfoDto>> MyCancelFreeze(
        int freezeId,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var customerId = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        return await CancelFreezeByIdAsync(freezeId, customerId.Value, userId, Roles.Customer, cancellationToken);
    }

    private async Task<ActionResult<FreezeMembershipInfoDto>> CancelFreezeByIdAsync(
        int freezeId,
        int? requiredCustomerId,
        string actorId,
        string actorRole,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var freeze = await dbContext.MembershipFreezes
            .FirstOrDefaultAsync(f => f.Id == freezeId, cancellationToken);

        if (freeze is null || freeze.UnfrozenAtUtc is not null)
        {
            return Problem(detail: "This freeze booking was not found or is already cancelled.", statusCode: StatusCodes.Status404NotFound);
        }

        var membership = await dbContext.CustomerMemberships
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .FirstOrDefaultAsync(m => m.Id == freeze.CustomerMembershipId, cancellationToken);

        if (membership is null || (requiredCustomerId.HasValue && membership.CustomerRecordId != requiredCustomerId.Value))
        {
            return Problem(detail: "Membership not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (today > freeze.StartDate)
        {
            return Problem(detail: "Only upcoming or same-day freezes can be cancelled.", statusCode: StatusCodes.Status400BadRequest);
        }

        var refundDays = freeze.PlannedDays;
        freeze.ActualDaysUsed = 0;
        freeze.UnfrozenAtUtc = DateTime.UtcNow;
        freeze.UnfrozenByUserId = actorId;

        var oldEndDate = membership.EndDate;
        membership.EndDate = membership.EndDate.AddDays(-refundDays);
        membership.FreezeDaysUsed = Math.Max(0, membership.FreezeDaysUsed - refundDays);

        var scheduled = await dbContext.CustomerMemberships
            .Where(m => m.CustomerRecordId == membership.CustomerRecordId
                && m.Id != membership.Id
                && m.Status == CustomerMembershipStatus.Scheduled
                && m.StartDate >= oldEndDate)
            .OrderBy(m => m.StartDate)
            .ToListAsync(cancellationToken);

        foreach (var next in scheduled)
        {
            next.StartDate = next.StartDate.AddDays(-refundDays);
            next.EndDate = next.EndDate.AddDays(-refundDays);
        }

        dbContext.StaffAuditLogs.Add(BuildAuditLog(
            actorId,
            actorRole,
            membership.CustomerRecord,
            "MembershipFreezeCancelled",
            $"Cancelled booked freeze #{freeze.Id} ({freeze.StartDate:yyyy-MM-dd} to {freeze.EndDate:yyyy-MM-dd}), returned {refundDays} day(s)."));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return Problem(
                detail: "This membership was just updated by another request. Please refresh and try again.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(await BuildFreezeInfoAsync(membership, today, cancellationToken));
    }

    private async Task<ActionResult<FreezeMembershipInfoDto>> FreezeCoreAsync(
        int membershipId,
        int? requiredCustomerId,
        FreezeMembershipRequest request,
        string actorId,
        string actorRole,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is not null && reason.Length > 300)
        {
            return Problem(detail: "Reason must be at most 300 characters.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var membership = await dbContext.CustomerMemberships
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .FirstOrDefaultAsync(m => m.Id == membershipId, cancellationToken);

        if (membership is null || (requiredCustomerId.HasValue && membership.CustomerRecordId != requiredCustomerId.Value))
        {
            return Problem(detail: "Membership not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (membership.Status != CustomerMembershipStatus.Active || membership.StartDate > today || membership.EndDate < today)
        {
            return Problem(detail: "Only active memberships can be frozen.", statusCode: StatusCodes.Status400BadRequest);
        }

        var policy = await LoadFreezePolicyAsync(cancellationToken);
        if (!policy.Allowed)
        {
            return Problem(detail: "Membership freezing is currently turned off.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!IsRoleAllowedToFreeze(actorRole, policy.AllowedRoles))
        {
            return Problem(detail: "Your role is not allowed to freeze memberships.", statusCode: StatusCodes.Status403Forbidden);
        }

        if (membership.FreezeDaysAllowed <= 0)
        {
            return Problem(detail: "This membership cannot be frozen.", statusCode: StatusCodes.Status400BadRequest);
        }

        var startDate = request.StartDate ?? today;
        if (startDate < today)
        {
            return Problem(detail: "Freeze start date cannot be in the past.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (startDate > membership.EndDate)
        {
            return Problem(detail: "Freeze must start before the membership ends.", statusCode: StatusCodes.Status400BadRequest);
        }

        var endDate = request.EndDate ?? startDate.AddDays(request.Days);
        if (endDate <= startDate)
        {
            return Problem(detail: "Freeze end date must be after the start date.", statusCode: StatusCodes.Status400BadRequest);
        }

        var days = endDate.DayNumber - startDate.DayNumber;
        if (days < policy.MinDays)
        {
            return Problem(
                detail: $"Minimum freeze length is {policy.MinDays} days.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // Cancelled freezes (ActualDaysUsed == 0) do not count toward the maximum
        var freezeCount = await dbContext.MembershipFreezes
            .CountAsync(f => f.CustomerMembershipId == membership.Id && f.ActualDaysUsed != 0, cancellationToken);
        if (freezeCount >= policy.MaxCount)
        {
            return Problem(
                detail: "Maximum number of freezes for this membership has been reached.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var remaining = membership.FreezeDaysAllowed - membership.FreezeDaysUsed;
        if (days > remaining)
        {
            return Problem(detail: "Not enough freeze days remaining.", statusCode: StatusCodes.Status400BadRequest);
        }

        var hasOverlap = await dbContext.MembershipFreezes
            .AnyAsync(f => f.CustomerMembershipId == membership.Id
                && f.UnfrozenAtUtc == null
                && startDate < f.EndDate
                && f.StartDate < endDate, cancellationToken);

        if (hasOverlap)
        {
            return Problem(detail: "This freeze range overlaps an existing freeze.", statusCode: StatusCodes.Status409Conflict);
        }

        var activeOrUpcomingTrainer = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.CustomerRecordId == membership.CustomerRecordId
                && a.EndDate == null
                && (a.PeriodEndDate == null || a.PeriodEndDate >= today))
            .OrderByDescending(a => a.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeOrUpcomingTrainer is not null && !request.ConfirmTrainerNotFrozen)
        {
            var message = activeOrUpcomingTrainer.PeriodEndDate.HasValue
                ? $"Your trainer subscription will NOT be frozen. It still ends on {activeOrUpcomingTrainer.PeriodEndDate.Value:yyyy-MM-dd}."
                : "Your trainer subscription will NOT be frozen.";
            return Problem(
                detail: message,
                statusCode: StatusCodes.Status409Conflict);
        }

        var freeze = new MembershipFreeze
        {
            CustomerMembershipId = membership.Id,
            StartDate = startDate,
            PlannedDays = days,
            EndDate = endDate,
            Reason = reason,
            FrozenByUserId = actorId,
            CreatedAtUtc = DateTime.UtcNow
        };

        var oldEndDate = membership.EndDate;
        membership.EndDate = membership.EndDate.AddDays(days);
        membership.FreezeDaysUsed += days;

        // Shift all later Scheduled memberships for this customer so they never overlap
        var scheduled = await dbContext.CustomerMemberships
            .Where(m => m.CustomerRecordId == membership.CustomerRecordId
                && m.Id != membership.Id
                && m.Status == CustomerMembershipStatus.Scheduled
                && m.StartDate >= oldEndDate)
            .OrderBy(m => m.StartDate)
            .ToListAsync(cancellationToken);

        foreach (var next in scheduled)
        {
            next.StartDate = next.StartDate.AddDays(days);
            next.EndDate = next.EndDate.AddDays(days);
        }

        dbContext.MembershipFreezes.Add(freeze);
        dbContext.StaffAuditLogs.Add(BuildAuditLog(
            actorId,
            actorRole,
            membership.CustomerRecord,
            "MembershipFrozen",
            $"Froze membership #{membership.Id} for {days} day(s) ({startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd})."));
        await AddTrainerFreezeNotificationsAsync(
            membership.CustomerRecord,
            today,
            TrainerNotification.TypeClientFrozen,
            "Client frozen",
            $"{membership.CustomerRecord.FullName}'s membership was frozen from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}.",
            cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return Problem(
                detail: "This membership was just updated by another request. Please refresh and try again.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(await BuildFreezeInfoAsync(membership, today, cancellationToken));
    }

    private async Task<ActionResult<FreezeMembershipInfoDto>> UnfreezeCoreAsync(
        int membershipId,
        int? requiredCustomerId,
        string actorId,
        string actorRole,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var membership = await dbContext.CustomerMemberships
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .FirstOrDefaultAsync(m => m.Id == membershipId, cancellationToken);

        if (membership is null || (requiredCustomerId.HasValue && membership.CustomerRecordId != requiredCustomerId.Value))
        {
            return Problem(detail: "Membership not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var policy = await LoadFreezePolicyAsync(cancellationToken);

        // Allow unfreezing active freezes OR cancelling booked future freezes
        var activeFreeze = await dbContext.MembershipFreezes
            .Where(f => f.CustomerMembershipId == membership.Id
                && f.UnfrozenAtUtc == null
                && today < f.EndDate)
            .OrderBy(f => f.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeFreeze is null)
        {
            return Problem(detail: "This membership has no active or upcoming freeze.", statusCode: StatusCodes.Status400BadRequest);
        }

        var actualDaysUsed = today <= activeFreeze.StartDate
            ? 0
            : today.DayNumber - activeFreeze.StartDate.DayNumber;

        if (actualDaysUsed > 0 && actualDaysUsed < policy.MinDays)
        {
            return Problem(
                detail: $"You cannot unfreeze before the minimum freeze length ({policy.MinDays} days) has passed.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var refundDays = Math.Max(0, activeFreeze.PlannedDays - actualDaysUsed);

        activeFreeze.ActualDaysUsed = actualDaysUsed;
        activeFreeze.UnfrozenAtUtc = DateTime.UtcNow;
        activeFreeze.UnfrozenByUserId = actorId;
        activeFreeze.EndDate = today > activeFreeze.StartDate ? today : activeFreeze.StartDate.AddDays(1);

        await AddTrainerFreezeNotificationsAsync(
            membership.CustomerRecord,
            today,
            TrainerNotification.TypeClientUnfrozen,
            "Client unfrozen",
            $"{membership.CustomerRecord.FullName}'s membership was unfrozen (effective {activeFreeze.EndDate:yyyy-MM-dd}).",
            cancellationToken);

        if (refundDays > 0)
        {
            var oldEndDate = membership.EndDate;
            membership.EndDate = membership.EndDate.AddDays(-refundDays);
            membership.FreezeDaysUsed = Math.Max(0, membership.FreezeDaysUsed - refundDays);

            var scheduled = await dbContext.CustomerMemberships
                .Where(m => m.CustomerRecordId == membership.CustomerRecordId
                    && m.Id != membership.Id
                    && m.Status == CustomerMembershipStatus.Scheduled
                    && m.StartDate >= oldEndDate)
                .OrderBy(m => m.StartDate)
                .ToListAsync(cancellationToken);

            foreach (var next in scheduled)
            {
                next.StartDate = next.StartDate.AddDays(-refundDays);
                next.EndDate = next.EndDate.AddDays(-refundDays);
            }
        }

        dbContext.StaffAuditLogs.Add(BuildAuditLog(
            actorId,
            actorRole,
            membership.CustomerRecord,
            "MembershipUnfrozen",
            $"Unfroze membership #{membership.Id}. Used {actualDaysUsed} day(s), returned {refundDays} day(s)."));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return Problem(
                detail: "This membership was just updated by another request. Please refresh and try again.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(await BuildFreezeInfoAsync(membership, today, cancellationToken));
    }

    private sealed record FreezePolicySnapshot(
        bool Allowed,
        int MinDays,
        int MaxCount,
        IReadOnlySet<string> AllowedRoles);

    private async Task AddTrainerFreezeNotificationsAsync(
        CustomerRecord customer,
        DateOnly today,
        string type,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        var assignments = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.CustomerRecordId == customer.Id && a.EndDate == null)
            .Where(a => a.PeriodEndDate == null || a.PeriodEndDate >= today)
            .Select(a => new { a.Id, a.TrainerProfileId })
            .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var seenTrainers = new HashSet<int>();
        foreach (var a in assignments)
        {
            if (!seenTrainers.Add(a.TrainerProfileId))
            {
                continue;
            }
            dbContext.TrainerNotifications.Add(new TrainerNotification
            {
                TrainerProfileId = a.TrainerProfileId,
                CustomerRecordId = customer.Id,
                TrainerAssignmentId = a.Id,
                Type = type,
                Title = title,
                Message = message,
                IsRead = false,
                CreatedAtUtc = nowUtc
            });
        }
    }

    private async Task<FreezePolicySnapshot> LoadFreezePolicyAsync(CancellationToken cancellationToken)
    {
        var keys = new[]
        {
            PolicySettingDefaults.FreezeAllowed,
            PolicySettingDefaults.FreezeMinDays,
            PolicySettingDefaults.FreezeMaxCountPerMembership,
            PolicySettingDefaults.FreezeAllowedRoles
        };

        var stored = await dbContext.PolicySettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.Ordinal, cancellationToken);

        var allowed = bool.TryParse(
            stored.GetValueOrDefault(PolicySettingDefaults.FreezeAllowed),
            out var b) && b;

        var minDays = int.TryParse(
            stored.GetValueOrDefault(PolicySettingDefaults.FreezeMinDays),
            out var m) && m >= 3 ? m : 3;

        var maxCount = int.TryParse(
            stored.GetValueOrDefault(PolicySettingDefaults.FreezeMaxCountPerMembership),
            out var c) && c >= 0 ? c : 1;

        var rolesRaw = stored.GetValueOrDefault(PolicySettingDefaults.FreezeAllowedRoles) ?? "admin";
        var roles = rolesRaw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(r => r.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new FreezePolicySnapshot(allowed, minDays, maxCount, roles);
    }

    private static bool IsRoleAllowedToFreeze(string actorRole, IReadOnlySet<string> allowedRoles) =>
        string.Equals(actorRole, Roles.Admin, StringComparison.OrdinalIgnoreCase) ||
        allowedRoles.Contains(actorRole);

    private async Task<FreezeMembershipInfoDto> BuildFreezeInfoAsync(
        CustomerMembership membership,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var policy = await LoadFreezePolicyAsync(cancellationToken);
        var callerRole = User.IsInRole(Roles.Admin)
            ? Roles.Admin
            : User.IsInRole(Roles.Receptionist)
                ? Roles.Receptionist
                : Roles.Customer;

        var freezes = await dbContext.MembershipFreezes
            .AsNoTracking()
            .Where(f => f.CustomerMembershipId == membership.Id)
            .OrderByDescending(f => f.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var history = freezes
            .Select(f => new FreezeHistoryItemDto(
                f.Id,
                f.StartDate,
                f.PlannedDays,
                f.EndDate,
                f.ActualDaysUsed,
                f.UnfrozenAtUtc,
                f.Reason,
                f.UnfrozenAtUtc == null && f.StartDate <= today && today < f.EndDate,
                f.CreatedAtUtc))
            .ToList();

        var active = history.FirstOrDefault(h => h.IsActive);
        var remaining = Math.Max(0, membership.FreezeDaysAllowed - membership.FreezeDaysUsed);

        string? cannotFreezeReason = null;
        var nonCancelledCount = freezes.Count(f => f.ActualDaysUsed != 0);
        if (active is not null)
        {
            cannotFreezeReason = "This membership is already frozen.";
        }
        else if (!policy.Allowed)
        {
            cannotFreezeReason = "Membership freezing is currently turned off.";
        }
        else if (!IsRoleAllowedToFreeze(callerRole, policy.AllowedRoles))
        {
            cannotFreezeReason = "Your role is not allowed to freeze memberships.";
        }
        else if (membership.FreezeDaysAllowed <= 0)
        {
            cannotFreezeReason = "This membership cannot be frozen.";
        }
        else if (nonCancelledCount >= policy.MaxCount)
        {
            cannotFreezeReason = "Maximum number of freezes for this membership has been reached.";
        }
        else if (remaining < policy.MinDays)
        {
            cannotFreezeReason = $"Not enough freeze days remaining (minimum {policy.MinDays} days).";
        }

        var renewals = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.MembershipPackage)
            .Where(m => m.CustomerRecordId == membership.CustomerRecordId
                && m.Id != membership.Id
                && m.Status == CustomerMembershipStatus.Scheduled
                && m.StartDate >= membership.EndDate)
            .OrderBy(m => m.StartDate)
            .Select(m => new ScheduledRenewalPreviewDto(m.Id, m.MembershipPackage.Name, m.StartDate, m.EndDate))
            .ToListAsync(cancellationToken);

        return new FreezeMembershipInfoDto(
            membership.Id,
            membership.CustomerRecordId,
            membership.CustomerRecord.FullName,
            membership.CustomerRecord.Phone,
            membership.MembershipPackage.Name,
            membership.StartDate,
            membership.EndDate,
            membership.FreezeDaysAllowed,
            membership.FreezeDaysUsed,
            remaining,
            active is not null,
            policy.MinDays,
            policy.MaxCount,
            nonCancelledCount,
            cannotFreezeReason is null,
            cannotFreezeReason,
            active,
            history,
            renewals);
    }

    private StaffAuditLog BuildAuditLog(
        string actorId,
        string actorRole,
        CustomerRecord customer,
        string action,
        string details)
    {
        var actorName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.Identity?.Name
            ?? actorRole;

        return new StaffAuditLog
        {
            AdminUserId = actorId,
            ActorName = actorName,
            ActorRole = actorRole,
            TargetUserId = customer.Id.ToString(),
            TargetUserName = customer.FullName,
            TargetRole = "Customer",
            TargetType = "MembershipFreeze",
            Action = action,
            Details = details,
            CreatedAtUtc = DateTime.UtcNow
        };
    }
}
