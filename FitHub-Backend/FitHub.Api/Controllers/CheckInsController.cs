using System.Security.Claims;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Receptionist)]
public class CheckInsController(
    FitHubDbContext dbContext,
    IAuditLogger auditLogger) : ControllerBase
{
    [HttpGet("api/reception/check-ins/lookup")]
    public async Task<ActionResult<CheckInLookupResponseDto>> Lookup(
        [FromQuery] string? search,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var trimmed = search?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(trimmed))
        {
            return Ok(new CheckInLookupResponseDto(today, []));
        }

        var safeLimit = Math.Clamp(limit, 1, 25);
        var customers = await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c =>
                c.FullName.ToLower().Contains(trimmed) ||
                c.Phone.ToLower().Contains(trimmed))
            .OrderBy(c => c.FullName)
            .Take(safeLimit)
            .ToListAsync(cancellationToken);

        if (customers.Count == 0)
        {
            return Ok(new CheckInLookupResponseDto(today, []));
        }

        var minFreezeDays = await LoadMinFreezeDaysAsync(cancellationToken);
        var customerIds = customers.Select(c => c.Id).ToList();

        var existingCheckIns = await dbContext.CheckIns
            .AsNoTracking()
            .Where(ci => customerIds.Contains(ci.CustomerRecordId)
                && ci.CheckInDate == today
                && ci.UndoneAtUtc == null)
            .ToDictionaryAsync(ci => ci.CustomerRecordId, cancellationToken);

        var memberships = await dbContext.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.MembershipPackage)
            .Where(m => customerIds.Contains(m.CustomerRecordId)
                && m.Status != CustomerMembershipStatus.Cancelled)
            .ToListAsync(cancellationToken);

        var membershipIds = memberships.Select(m => m.Id).ToList();
        var activeFreezes = await dbContext.MembershipFreezes
            .AsNoTracking()
            .Where(f => membershipIds.Contains(f.CustomerMembershipId)
                && f.UnfrozenAtUtc == null
                && f.StartDate <= today
                && today < f.EndDate)
            .ToDictionaryAsync(f => f.CustomerMembershipId, cancellationToken);

        var dailyPasses = await dbContext.DailyPasses
            .AsNoTracking()
            .Where(d => customerIds.Contains(d.CustomerRecordId) && d.PassDate == today)
            .ToDictionaryAsync(d => d.CustomerRecordId, cancellationToken);

        var activeTrainers = await (
            from a in dbContext.TrainerAssignments.AsNoTracking()
            join t in dbContext.TrainerProfiles.AsNoTracking() on a.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where customerIds.Contains(a.CustomerRecordId)
                && a.EndDate == null
                && a.StartDate <= today
                && (a.PeriodEndDate == null || a.PeriodEndDate >= today)
                && t.IsActive
            select new { a.CustomerRecordId, TrainerName = u.FullName ?? u.UserName ?? "Trainer" }
        ).ToDictionaryAsync(x => x.CustomerRecordId, x => x.TrainerName, cancellationToken);

        var items = new List<CheckInLookupItemDto>(customers.Count);
        foreach (var customer in customers)
        {
            var trainerName = activeTrainers.GetValueOrDefault(customer.Id);
            var hasActiveTrainer = trainerName is not null;

            if (existingCheckIns.TryGetValue(customer.Id, out var existing))
            {
                items.Add(new CheckInLookupItemDto(
                    customer.Id,
                    customer.FullName,
                    customer.Phone,
                    "AlreadyCheckedIn",
                    "Already checked in today.",
                    existing.SourceType.ToString(),
                    null,
                    null,
                    null,
                    null,
                    trainerName,
                    hasActiveTrainer,
                    existing.Id,
                    existing.CheckedInAtUtc,
                    null));
                continue;
            }

            var customerMemberships = memberships
                .Where(m => m.CustomerRecordId == customer.Id)
                .ToList();

            var activeMembership = customerMemberships
                .Where(m => m.Status == CustomerMembershipStatus.Active
                    && m.StartDate <= today
                    && m.EndDate >= today)
                .OrderByDescending(m => m.EndDate)
                .FirstOrDefault();

            if (activeMembership is not null)
            {
                if (activeFreezes.TryGetValue(activeMembership.Id, out var freeze))
                {
                    var preview = BuildFreezePreview(activeMembership, freeze, today, minFreezeDays);
                    items.Add(new CheckInLookupItemDto(
                        customer.Id,
                        customer.FullName,
                        customer.Phone,
                        "Frozen",
                        $"Membership frozen from {freeze.StartDate:yyyy-MM-dd} to {freeze.EndDate:yyyy-MM-dd}.",
                        CheckInSourceType.Membership.ToString(),
                        activeMembership.MembershipPackage.Name,
                        activeMembership.StartDate,
                        activeMembership.EndDate,
                        Math.Max(0, activeMembership.EndDate.DayNumber - today.DayNumber),
                        trainerName,
                        hasActiveTrainer,
                        null,
                        null,
                        preview));
                }
                else
                {
                    items.Add(new CheckInLookupItemDto(
                        customer.Id,
                        customer.FullName,
                        customer.Phone,
                        "Eligible",
                        "Active membership.",
                        CheckInSourceType.Membership.ToString(),
                        activeMembership.MembershipPackage.Name,
                        activeMembership.StartDate,
                        activeMembership.EndDate,
                        Math.Max(0, activeMembership.EndDate.DayNumber - today.DayNumber),
                        trainerName,
                        hasActiveTrainer,
                        null,
                        null,
                        null));
                }
                continue;
            }

            if (dailyPasses.ContainsKey(customer.Id))
            {
                items.Add(new CheckInLookupItemDto(
                    customer.Id,
                    customer.FullName,
                    customer.Phone,
                    "Eligible",
                    "Active daily pass for today.",
                    CheckInSourceType.DailyPass.ToString(),
                    "Daily Pass",
                    today,
                    today,
                    0,
                    trainerName,
                    hasActiveTrainer,
                    null,
                    null,
                    null));
                continue;
            }

            var upcoming = customerMemberships
                .Where(m => m.StartDate > today)
                .OrderBy(m => m.StartDate)
                .FirstOrDefault();

            if (upcoming is not null)
            {
                items.Add(new CheckInLookupItemDto(
                    customer.Id,
                    customer.FullName,
                    customer.Phone,
                    "NotStarted",
                    $"Membership starts on {upcoming.StartDate:yyyy-MM-dd}.",
                    CheckInSourceType.Membership.ToString(),
                    upcoming.MembershipPackage.Name,
                    upcoming.StartDate,
                    upcoming.EndDate,
                    null,
                    trainerName,
                    hasActiveTrainer,
                    null,
                    null,
                    null));
                continue;
            }

            var latestExpired = customerMemberships
                .Where(m => m.EndDate < today)
                .OrderByDescending(m => m.EndDate)
                .FirstOrDefault();

            if (latestExpired is not null)
            {
                items.Add(new CheckInLookupItemDto(
                    customer.Id,
                    customer.FullName,
                    customer.Phone,
                    "Expired",
                    $"Membership expired on {latestExpired.EndDate:yyyy-MM-dd}.",
                    CheckInSourceType.Membership.ToString(),
                    latestExpired.MembershipPackage.Name,
                    latestExpired.StartDate,
                    latestExpired.EndDate,
                    0,
                    trainerName,
                    hasActiveTrainer,
                    null,
                    null,
                    null));
                continue;
            }

            items.Add(new CheckInLookupItemDto(
                customer.Id,
                customer.FullName,
                customer.Phone,
                "NoAccess",
                "No active membership or daily pass for today.",
                null,
                null,
                null,
                null,
                null,
                trainerName,
                hasActiveTrainer,
                null,
                null,
                null));
        }

        return Ok(new CheckInLookupResponseDto(today, items));
    }

    [HttpGet("api/reception/check-ins/today")]
    public async Task<ActionResult<CheckInTodayResponseDto>> GetToday(
        [FromQuery] DateOnly? date,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var targetDate = date ?? today;

        var rows = await (
            from ci in dbContext.CheckIns.AsNoTracking()
            join c in dbContext.CustomerRecords.AsNoTracking() on ci.CustomerRecordId equals c.Id
            join m in dbContext.CustomerMemberships.AsNoTracking() on ci.CustomerMembershipId equals m.Id into mg
            from m in mg.DefaultIfEmpty()
            join p in dbContext.MembershipPackages.AsNoTracking() on m.MembershipPackageId equals p.Id into pg
            from p in pg.DefaultIfEmpty()
            join tp in dbContext.TrainerProfiles.AsNoTracking() on ci.TrainerProfileId equals tp.Id into tpg
            from tp in tpg.DefaultIfEmpty()
            join tu in dbContext.Users.AsNoTracking() on tp.UserId equals tu.Id into tug
            from tu in tug.DefaultIfEmpty()
            join su in dbContext.Users.AsNoTracking() on ci.CheckedInByUserId equals su.Id into sug
            from su in sug.DefaultIfEmpty()
            where ci.CheckInDate == targetDate && ci.UndoneAtUtc == null
            orderby ci.CheckedInAtUtc descending
            select new CheckInItemDto(
                ci.Id,
                ci.CustomerRecordId,
                c.FullName,
                c.Phone,
                ci.CheckInDate,
                ci.CheckedInAtUtc,
                ci.SourceType.ToString(),
                ci.SourceType == CheckInSourceType.DailyPass ? "Daily Pass" : p != null ? p.Name : null,
                ci.Method.ToString(),
                ci.IsTrainingSession,
                tu != null ? (tu.FullName ?? tu.UserName) : null,
                ci.CheckedInByUserId,
                su != null ? (su.FullName ?? su.UserName ?? "Staff") : "Staff",
                targetDate == today)
        ).ToListAsync(cancellationToken);

        return Ok(new CheckInTodayResponseDto(targetDate, rows.Count, rows));
    }

    [HttpGet("api/reception/check-ins/today/count")]
    public async Task<ActionResult<CheckInTodayCountDto>> GetTodayCount(
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var count = await dbContext.CheckIns
            .AsNoTracking()
            .CountAsync(ci => ci.CheckInDate == today && ci.UndoneAtUtc == null, cancellationToken);

        return Ok(new CheckInTodayCountDto(today, count));
    }

    [HttpPost("api/reception/check-ins")]
    public async Task<ActionResult<CreateCheckInResponseDto>> Create(
        [FromBody] CreateCheckInRequest request,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var actor = GetAuditActor();
        var nowUtc = DateTime.UtcNow;

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var customer = await dbContext.CustomerRecords
            .FirstOrDefaultAsync(c => c.Id == request.CustomerRecordId, cancellationToken);

        if (customer is null)
        {
            return NotFound(new { message = "Customer not found." });
        }

        var alreadyCheckedIn = await dbContext.CheckIns
            .AnyAsync(ci => ci.CustomerRecordId == customer.Id
                && ci.CheckInDate == today
                && ci.UndoneAtUtc == null, cancellationToken);

        if (alreadyCheckedIn)
        {
            return Conflict(new { message = "This customer has already checked in today." });
        }

        var activeMembership = await dbContext.CustomerMemberships
            .Include(m => m.MembershipPackage)
            .Where(m => m.CustomerRecordId == customer.Id
                && m.Status == CustomerMembershipStatus.Active
                && m.StartDate <= today
                && m.EndDate >= today)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(cancellationToken);

        CheckInSourceType sourceType;
        int? membershipId = null;
        int? dailyPassId = null;
        string? packageName = null;
        bool freezeEnded = false;
        CheckInFreezePreviewDto? freezeSummary = null;

        if (activeMembership is not null)
        {
            var activeFreeze = await dbContext.MembershipFreezes
                .FirstOrDefaultAsync(f => f.CustomerMembershipId == activeMembership.Id
                    && f.UnfrozenAtUtc == null
                    && f.StartDate <= today
                    && today < f.EndDate, cancellationToken);

            if (activeFreeze is not null)
            {
                var minFreezeDays = await LoadMinFreezeDaysAsync(cancellationToken);
                freezeSummary = BuildFreezePreview(activeMembership, activeFreeze, today, minFreezeDays);

                if (!request.EndFreezeConfirmed)
                {
                    return Conflict(new
                    {
                        message = "This membership is currently frozen. Confirm ending the freeze to check in.",
                        requiresFreezeConfirmation = true,
                        freezePreview = freezeSummary
                    });
                }

                // Exception used ONLY by Check-in:
                // - Started today: cancel it (0 days used, full planned days refunded).
                // - Started earlier & < min_days: charge min_days to balance, extend only by actual days frozen.
                // - Otherwise: normal unfreeze.
                var refundEndDateDays = Math.Max(0, activeFreeze.PlannedDays - freezeSummary.ActualDaysFrozen);
                var refundBalanceDays = Math.Max(0, activeFreeze.PlannedDays - freezeSummary.DaysChargedToBalance);

                activeFreeze.ActualDaysUsed = freezeSummary.DaysChargedToBalance;
                activeFreeze.UnfrozenAtUtc = nowUtc;
                activeFreeze.UnfrozenByUserId = actor.UserId;
                activeFreeze.EndDate = today > activeFreeze.StartDate
                    ? today
                    : activeFreeze.StartDate.AddDays(1);

                var oldEndDate = activeMembership.EndDate;
                if (refundEndDateDays > 0)
                {
                    activeMembership.EndDate = activeMembership.EndDate.AddDays(-refundEndDateDays);

                    var scheduled = await dbContext.CustomerMemberships
                        .Where(m => m.CustomerRecordId == activeMembership.CustomerRecordId
                            && m.Id != activeMembership.Id
                            && m.Status == CustomerMembershipStatus.Scheduled
                            && m.StartDate >= oldEndDate)
                        .OrderBy(m => m.StartDate)
                        .ToListAsync(cancellationToken);

                    foreach (var next in scheduled)
                    {
                        next.StartDate = next.StartDate.AddDays(-refundEndDateDays);
                        next.EndDate = next.EndDate.AddDays(-refundEndDateDays);
                    }
                }

                if (refundBalanceDays > 0)
                {
                    activeMembership.FreezeDaysUsed = Math.Max(0, activeMembership.FreezeDaysUsed - refundBalanceDays);
                }

                freezeEnded = true;
                auditLogger.Add(
                    actor,
                    "MembershipUnfrozen",
                    "CustomerMembership",
                    activeMembership.Id.ToString(),
                    customer.FullName,
                    Roles.Customer,
                    $"Freeze ended at check-in. Actual days frozen: {freezeSummary.ActualDaysFrozen}, charged to balance: {freezeSummary.DaysChargedToBalance}.");
            }

            sourceType = CheckInSourceType.Membership;
            membershipId = activeMembership.Id;
            packageName = activeMembership.MembershipPackage.Name;
        }
        else
        {
            var dailyPass = await dbContext.DailyPasses
                .FirstOrDefaultAsync(d => d.CustomerRecordId == customer.Id && d.PassDate == today, cancellationToken);

            if (dailyPass is null)
            {
                return BadRequest(new { message = "Customer does not have an active membership or daily pass for today." });
            }

            sourceType = CheckInSourceType.DailyPass;
            dailyPassId = dailyPass.Id;
            packageName = "Daily Pass";
        }

        // Mark as a training session only when the customer has a current assignment with an active trainer.
        var activeTrainer = await (
            from a in dbContext.TrainerAssignments.AsNoTracking()
            join t in dbContext.TrainerProfiles.AsNoTracking() on a.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where a.CustomerRecordId == customer.Id
                && a.EndDate == null
                && a.StartDate <= today
                && (a.PeriodEndDate == null || a.PeriodEndDate >= today)
                && t.IsActive
            select new { TrainerProfileId = t.Id, TrainerName = u.FullName ?? u.UserName ?? "Trainer" }
        ).FirstOrDefaultAsync(cancellationToken);

        var checkIn = new CheckIn
        {
            CustomerRecordId = customer.Id,
            CheckInDate = today,
            CheckedInAtUtc = nowUtc,
            SourceType = sourceType,
            CustomerMembershipId = membershipId,
            DailyPassId = dailyPassId,
            Method = request.Method,
            TrainerProfileId = activeTrainer?.TrainerProfileId,
            IsTrainingSession = activeTrainer is not null,
            CheckedInByUserId = actor.UserId
        };

        dbContext.CheckIns.Add(checkIn);

        try
        {
            // Save once to get checkIn.Id before writing audit log
            await dbContext.SaveChangesAsync(cancellationToken);

            auditLogger.Add(
                actor,
                "CheckIn.Created",
                "CheckIn",
                checkIn.Id.ToString(),
                customer.FullName,
                Roles.Customer,
                $"Method: {checkIn.Method}, Source: {checkIn.SourceType}" +
                (checkIn.IsTrainingSession ? $", TrainingSession: true" : string.Empty) +
                (freezeEnded ? ", FreezeEnded: true" : string.Empty));

            await dbContext.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(cancellationToken);
            return Conflict(new { message = "This record was just updated by another request. Please refresh and try again." });
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(cancellationToken);
            return Conflict(new { message = "This customer has already checked in today." });
        }

        var todayCount = await dbContext.CheckIns
            .AsNoTracking()
            .CountAsync(ci => ci.CheckInDate == today && ci.UndoneAtUtc == null, cancellationToken);

        var dto = new CheckInItemDto(
            checkIn.Id,
            customer.Id,
            customer.FullName,
            customer.Phone,
            checkIn.CheckInDate,
            checkIn.CheckedInAtUtc,
            checkIn.SourceType.ToString(),
            packageName,
            checkIn.Method.ToString(),
            checkIn.IsTrainingSession,
            activeTrainer?.TrainerName,
            actor.UserId,
            actor.Name,
            true);

        return Ok(new CreateCheckInResponseDto(dto, todayCount, freezeEnded, freezeSummary));
    }

    [HttpPost("api/reception/check-ins/{id:int}/undo")]
    public async Task<ActionResult<CheckInTodayCountDto>> Undo(
        int id,
        [FromBody] UndoCheckInRequest? request,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var actor = GetAuditActor();

        var checkIn = await dbContext.CheckIns
            .Include(ci => ci.CustomerRecord)
            .FirstOrDefaultAsync(ci => ci.Id == id, cancellationToken);

        if (checkIn is null)
        {
            return NotFound(new { message = "Check-in not found." });
        }

        if (checkIn.UndoneAtUtc is not null)
        {
            return Conflict(new { message = "This check-in has already been undone." });
        }

        if (checkIn.CheckInDate != today)
        {
            return BadRequest(new { message = "Only today's check-ins can be undone." });
        }

        checkIn.UndoneAtUtc = DateTime.UtcNow;
        checkIn.UndoneByUserId = actor.UserId;
        checkIn.UndoReason = string.IsNullOrWhiteSpace(request?.Reason) ? null : request.Reason.Trim();

        auditLogger.Add(
            actor,
            "CheckIn.Undone",
            "CheckIn",
            checkIn.Id.ToString(),
            checkIn.CustomerRecord.FullName,
            Roles.Customer,
            checkIn.UndoReason is null ? "Check-in undone." : $"Check-in undone: {checkIn.UndoReason}");

        await dbContext.SaveChangesAsync(cancellationToken);

        var count = await dbContext.CheckIns
            .AsNoTracking()
            .CountAsync(ci => ci.CheckInDate == today && ci.UndoneAtUtc == null, cancellationToken);

        return Ok(new CheckInTodayCountDto(today, count));
    }

    private async Task<int> LoadMinFreezeDaysAsync(CancellationToken cancellationToken)
    {
        var raw = await dbContext.PolicySettings
            .AsNoTracking()
            .Where(s => s.Key == PolicySettingDefaults.FreezeMinDays)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return int.TryParse(raw, out var m) && m >= 3 ? m : CustomerMembership.MinFreezeDays;
    }

    private static CheckInFreezePreviewDto BuildFreezePreview(
        CustomerMembership membership,
        MembershipFreeze freeze,
        DateOnly today,
        int minFreezeDays)
    {
        var startedToday = freeze.StartDate == today;
        var actualDaysFrozen = startedToday
            ? 0
            : Math.Max(0, today.DayNumber - freeze.StartDate.DayNumber);
        var isEarlyEnd = !startedToday && actualDaysFrozen < minFreezeDays;
        var daysChargedToBalance = startedToday
            ? 0
            : isEarlyEnd
                ? Math.Min(freeze.PlannedDays, minFreezeDays)
                : actualDaysFrozen;
        var refundEndDateDays = Math.Max(0, freeze.PlannedDays - actualDaysFrozen);
        var newMembershipEndDate = membership.EndDate.AddDays(-refundEndDateDays);

        return new CheckInFreezePreviewDto(
            freeze.Id,
            freeze.StartDate,
            freeze.EndDate,
            freeze.PlannedDays,
            actualDaysFrozen,
            minFreezeDays,
            startedToday,
            isEarlyEnd,
            daysChargedToBalance,
            actualDaysFrozen,
            membership.EndDate,
            newMembershipEndDate);
    }

    private AuditActor GetAuditActor()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var name = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue("name")
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? "Receptionist";
        var role = User.IsInRole(Roles.Admin) ? Roles.Admin : Roles.Receptionist;
        return new AuditActor(userId, name, role);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);
}
