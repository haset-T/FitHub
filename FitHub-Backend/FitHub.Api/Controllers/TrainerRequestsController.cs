using System.Security.Claims;
using System.Security.Cryptography;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

public sealed record CustomerTrainerOptionDto(
    int Id,
    string FullName,
    string Gender,
    string? Certification,
    int YearsOfExperience,
    string? Bio,
    string? PhotoUrl,
    int ActiveClientCount,
    int MaxClients,
    bool IsFull,
    decimal MonthlyFee,
    IReadOnlyList<MyTrainerShiftDto> Shifts);

public sealed record CreateTrainerRequestDto(
    int TrainerProfileId,
    DateOnly? StartDate);

public sealed record TrainerRequestItemDto(
    int Id,
    string ReferenceCode,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    int TrainerProfileId,
    string TrainerFullName,
    DateOnly RequestedStartDate,
    DateOnly PeriodEndDate,
    decimal FeeAmount,
    string Currency,
    string Status,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? ResolvedAtUtc,
    string? RejectionReason);

public sealed record ReceptionTrainerRequestsResponseDto(
    int PendingCount,
    IReadOnlyList<TrainerRequestItemDto> Items);

public sealed record ConfirmTrainerRequestDto(string PaymentMethod);

public sealed record RejectTrainerRequestDto(string? Reason);

[ApiController]
public class TrainerRequestsController(
    FitHubDbContext dbContext,
    IAuditLogger auditLogger) : ControllerBase
{
    private const int RequestExpiryDays = 3;

    // ─── Customer Endpoints ───────────────────────────────────────────────

    [Authorize(Roles = Roles.Customer)]
    [HttpGet("api/customers/me/trainers/available")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<CustomerTrainerOptionDto>>> GetAvailableTrainers(
        [FromQuery] string? specialty = null,
        CancellationToken cancellationToken = default)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var fee = await dbContext.TrainerFeeSettings
            .AsNoTracking()
            .Where(f => f.Id == 1)
            .Select(f => (decimal?)f.MonthlyFee)
            .FirstOrDefaultAsync(cancellationToken) ?? 0m;

        var trimmedSpecialty = specialty?.Trim().ToLowerInvariant();

        var query =
            from t in dbContext.TrainerProfiles.AsNoTracking().Include(x => x.Shifts)
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.IsActive && u.IsActive
            select new
            {
                t.Id,
                FullName = u.FullName ?? u.UserName ?? "Trainer",
                t.Gender,
                t.Certification,
                t.YearsOfExperience,
                t.Bio,
                t.PhotoUrl,
                t.Shifts,
                ActiveClientCount = dbContext.TrainerAssignments.Count(a =>
                    a.TrainerProfileId == t.Id &&
                    a.EndDate == null &&
                    a.StartDate <= today &&
                    (a.PeriodEndDate == null || a.PeriodEndDate >= today))
            };

        if (!string.IsNullOrEmpty(trimmedSpecialty))
        {
            query = query.Where(x => x.Certification != null && x.Certification.ToLower().Contains(trimmedSpecialty));
        }

        var rows = await query.OrderBy(x => x.FullName).ToListAsync(cancellationToken);

        var result = rows.Select(x => new CustomerTrainerOptionDto(
            x.Id,
            x.FullName,
            x.Gender.ToString(),
            x.Certification,
            x.YearsOfExperience,
            x.Bio,
            x.PhotoUrl,
            x.ActiveClientCount,
            TrainerProfile.MaxClientsPerTrainer,
            x.ActiveClientCount >= TrainerProfile.MaxClientsPerTrainer,
            fee,
            x.Shifts
                .OrderBy(s => s.DayOfWeek)
                .ThenBy(s => s.StartTime)
                .Select(s => new MyTrainerShiftDto(s.Id, s.DayOfWeek, s.StartTime, s.EndTime))
                .ToList()))
            .ToList();

        return Ok(result);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpGet("api/customers/me/trainer-requests")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<TrainerRequestItemDto>>> GetMyRequests(
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Ok(Array.Empty<TrainerRequestItemDto>());
        }

        await ExpireStaleRequestsAsync(customerId.Value, cancellationToken);

        var items = await (
            from r in dbContext.TrainerRequests.AsNoTracking()
            join c in dbContext.CustomerRecords.AsNoTracking() on r.CustomerRecordId equals c.Id
            join t in dbContext.TrainerProfiles.AsNoTracking() on r.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where r.CustomerRecordId == customerId.Value
            orderby r.CreatedAtUtc descending
            select new TrainerRequestItemDto(
                r.Id,
                r.ReferenceCode,
                r.CustomerRecordId,
                c.FullName,
                c.Phone,
                r.TrainerProfileId,
                u.FullName ?? u.UserName ?? "Trainer",
                r.RequestedStartDate,
                r.PeriodEndDate,
                r.FeeAmount,
                r.Currency,
                r.Status.ToString(),
                DateTime.SpecifyKind(r.CreatedAtUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(r.ExpiresAtUtc, DateTimeKind.Utc),
                r.ResolvedAtUtc.HasValue ? DateTime.SpecifyKind(r.ResolvedAtUtc.Value, DateTimeKind.Utc) : null,
                r.RejectionReason))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/customers/me/trainer-requests")]
    public async Task<ActionResult<TrainerRequestItemDto>> CreateMyRequest(
        CreateTrainerRequestDto request,
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        await ExpireStaleRequestsAsync(customerId.Value, cancellationToken);

        var hasPending = await dbContext.TrainerRequests
            .AsNoTracking()
            .AnyAsync(r => r.CustomerRecordId == customerId.Value && r.Status == TrainerRequestStatus.Pending, cancellationToken);

        if (hasPending)
        {
            return Problem(
                detail: "You already have a pending trainer request. Cancel it first to choose another trainer.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var feeSetting = await dbContext.TrainerFeeSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == 1, cancellationToken);

        if (feeSetting is null || feeSetting.MonthlyFee <= 0)
        {
            return Problem(detail: "The trainer option is not available yet.", statusCode: StatusCodes.Status400BadRequest);
        }

        var trainer = await (
            from t in dbContext.TrainerProfiles.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            where t.Id == request.TrainerProfileId
            select new { t.Id, FullName = u.FullName ?? u.UserName ?? "Trainer", IsActive = t.IsActive && u.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (trainer is null || !trainer.IsActive)
        {
            return Problem(detail: "Selected trainer is not available.", statusCode: StatusCodes.Status400BadRequest);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var startDate = request.StartDate ?? today;
        var maxStart = today.AddDays(TrainerProfile.MaxStartDaysAhead);
        if (startDate < today || startDate > maxStart)
        {
            return Problem(
                detail: $"Start date must be between {today:yyyy-MM-dd} and {maxStart:yyyy-MM-dd}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var periodEndDate = startDate.AddDays(29);

        var coveringMembership = await dbContext.CustomerMemberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.CustomerRecordId == customerId.Value &&
                (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                m.StartDate <= startDate &&
                m.EndDate >= startDate,
                cancellationToken);

        if (!coveringMembership)
        {
            return Problem(
                detail: "You need an active or scheduled membership covering your trainer start date.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var hasActiveTrainer = await dbContext.TrainerAssignments
            .AsNoTracking()
            .AnyAsync(a =>
                a.CustomerRecordId == customerId.Value &&
                (a.EndDate == null || (a.PeriodEndDate != null && a.StartDate <= periodEndDate && a.PeriodEndDate >= startDate)),
                cancellationToken);

        if (hasActiveTrainer)
        {
            return Problem(detail: "You already have an active or overlapping trainer subscription.", statusCode: StatusCodes.Status409Conflict);
        }

        var overlappingCount = await dbContext.TrainerAssignments
            .AsNoTracking()
            .Where(a => a.TrainerProfileId == trainer.Id)
            .Where(TrainerAssignmentRules.OverlapsPeriod(startDate, periodEndDate))
            .CountAsync(cancellationToken);

        if (overlappingCount >= TrainerProfile.MaxClientsPerTrainer)
        {
            return Problem(detail: "This trainer is currently full for those dates.", statusCode: StatusCodes.Status409Conflict);
        }

        var now = DateTime.UtcNow;
        // End of RequestedStartDate in Ethiopian time (UTC+3) = 20:59:59 UTC of that date.
        var startDayEndUtc = startDate.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc).AddHours(-3);
        var threeDaysUtc = now.AddDays(RequestExpiryDays);
        var expiresAtUtc = startDayEndUtc < threeDaysUtc ? startDayEndUtc : threeDaysUtc;

        var entity = new TrainerRequest
        {
            ReferenceCode = $"TR-{RandomNumberGenerator.GetInt32(100000, 999999)}",
            CustomerRecordId = customerId.Value,
            TrainerProfileId = trainer.Id,
            RequestedStartDate = startDate,
            PeriodEndDate = periodEndDate,
            FeeAmount = feeSetting.MonthlyFee,
            Currency = "ETB",
            Status = TrainerRequestStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc
        };

        dbContext.TrainerRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var customer = await dbContext.CustomerRecords.AsNoTracking().FirstAsync(c => c.Id == customerId.Value, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new TrainerRequestItemDto(
            entity.Id,
            entity.ReferenceCode,
            entity.CustomerRecordId,
            customer.FullName,
            customer.Phone,
            entity.TrainerProfileId,
            trainer.FullName,
            entity.RequestedStartDate,
            entity.PeriodEndDate,
            entity.FeeAmount,
            entity.Currency,
            entity.Status.ToString(),
            DateTime.SpecifyKind(entity.CreatedAtUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(entity.ExpiresAtUtc, DateTimeKind.Utc),
            null,
            null));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/customers/me/trainer-requests/{id:int}/cancel")]
    public async Task<IActionResult> CancelMyRequest(int id, CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var req = await dbContext.TrainerRequests
            .FirstOrDefaultAsync(r => r.Id == id && r.CustomerRecordId == customerId.Value, cancellationToken);

        if (req is null)
        {
            return Problem(detail: "Trainer request not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (req.Status != TrainerRequestStatus.Pending)
        {
            return Problem(detail: "Only pending requests can be cancelled.", statusCode: StatusCodes.Status400BadRequest);
        }

        req.Status = TrainerRequestStatus.Cancelled;
        req.ResolvedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    // ─── Receptionist Endpoints ───────────────────────────────────────────

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("api/reception/trainer-requests")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ReceptionTrainerRequestsResponseDto>> GetReceptionRequests(
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        await ExpireStaleRequestsAsync(null, cancellationToken);

        var pendingCount = await dbContext.TrainerRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == TrainerRequestStatus.Pending, cancellationToken);

        var query =
            from r in dbContext.TrainerRequests.AsNoTracking()
            join c in dbContext.CustomerRecords.AsNoTracking() on r.CustomerRecordId equals c.Id
            join t in dbContext.TrainerProfiles.AsNoTracking() on r.TrainerProfileId equals t.Id
            join u in dbContext.Users.AsNoTracking() on t.UserId equals u.Id
            select new { Request = r, Customer = c, TrainerName = u.FullName ?? u.UserName ?? "Trainer" };

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<TrainerRequestStatus>(status, ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(x => x.Request.Status == parsedStatus);
        }

        var trimmed = search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(trimmed))
        {
            query = query.Where(x =>
                x.Request.ReferenceCode.ToLower().Contains(trimmed) ||
                x.Customer.FullName.ToLower().Contains(trimmed) ||
                x.Customer.Phone.ToLower().Contains(trimmed));
        }

        var items = await query
            .OrderBy(x => x.Request.Status == TrainerRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(x => x.Request.CreatedAtUtc)
            .Take(100)
            .Select(x => new TrainerRequestItemDto(
                x.Request.Id,
                x.Request.ReferenceCode,
                x.Request.CustomerRecordId,
                x.Customer.FullName,
                x.Customer.Phone,
                x.Request.TrainerProfileId,
                x.TrainerName,
                x.Request.RequestedStartDate,
                x.Request.PeriodEndDate,
                x.Request.FeeAmount,
                x.Request.Currency,
                x.Request.Status.ToString(),
                DateTime.SpecifyKind(x.Request.CreatedAtUtc, DateTimeKind.Utc),
                DateTime.SpecifyKind(x.Request.ExpiresAtUtc, DateTimeKind.Utc),
                x.Request.ResolvedAtUtc.HasValue ? DateTime.SpecifyKind(x.Request.ResolvedAtUtc.Value, DateTimeKind.Utc) : null,
                x.Request.RejectionReason))
            .ToListAsync(cancellationToken);

        return Ok(new ReceptionTrainerRequestsResponseDto(pendingCount, items));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/trainer-requests/{id:int}/confirm")]
    public async Task<IActionResult> ConfirmRequest(
        int id,
        ConfirmTrainerRequestDto body,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        if (!Enum.TryParse<PaymentMethod>(body.PaymentMethod, ignoreCase: true, out var method) ||
            (method != PaymentMethod.Cash && method != PaymentMethod.BankTransfer))
        {
            return Problem(detail: "Payment method must be Cash or BankTransfer.", statusCode: StatusCodes.Status400BadRequest);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<IActionResult>(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var req = await dbContext.TrainerRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (req is null)
            {
                return Problem(detail: "Trainer request not found.", statusCode: StatusCodes.Status404NotFound);
            }

            if (req.Status == TrainerRequestStatus.Pending && req.ExpiresAtUtc <= DateTime.UtcNow)
            {
                req.Status = TrainerRequestStatus.Expired;
                req.ResolvedAtUtc = DateTime.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return Problem(detail: "This trainer request has expired.", statusCode: StatusCodes.Status409Conflict);
            }

            if (req.Status != TrainerRequestStatus.Pending)
            {
                return Problem(detail: $"This request is already {req.Status}.", statusCode: StatusCodes.Status409Conflict);
            }

            var today = DiscountOfferService.TodayEthiopia();
            var startDate = req.RequestedStartDate < today ? today : req.RequestedStartDate;
            var periodEndDate = startDate.AddDays(29);

            // Re-check membership covering start date.
            var hasMembership = await dbContext.CustomerMemberships
                .AsNoTracking()
                .AnyAsync(m =>
                    m.CustomerRecordId == req.CustomerRecordId &&
                    (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                    m.StartDate <= startDate &&
                    m.EndDate >= startDate,
                    cancellationToken);

            if (!hasMembership)
            {
                return Problem(
                    detail: "Customer does not have an active or scheduled membership for this start date. Do not charge.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            // Re-check overlap.
            var hasOverlap = await dbContext.TrainerAssignments
                .AsNoTracking()
                .AnyAsync(a =>
                    a.CustomerRecordId == req.CustomerRecordId &&
                    (a.EndDate == null || (a.PeriodEndDate != null && a.StartDate <= periodEndDate && a.PeriodEndDate >= startDate)),
                    cancellationToken);

            if (hasOverlap)
            {
                return Problem(
                    detail: "Customer already has an active or overlapping trainer subscription. Do not charge.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            // Re-check 15-client limit.
            var overlappingCount = await dbContext.TrainerAssignments
                .AsNoTracking()
                .Where(a => a.TrainerProfileId == req.TrainerProfileId)
                .Where(TrainerAssignmentRules.OverlapsPeriod(startDate, periodEndDate))
                .CountAsync(cancellationToken);

            if (overlappingCount >= TrainerProfile.MaxClientsPerTrainer)
            {
                return Problem(
                    detail: $"Trainer is full ({overlappingCount}/{TrainerProfile.MaxClientsPerTrainer}). Do not charge.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            var assignment = new TrainerAssignment
            {
                CustomerRecordId = req.CustomerRecordId,
                TrainerProfileId = req.TrainerProfileId,
                StartDate = startDate,
                PeriodEndDate = periodEndDate,
                EndDate = null,
                AssignedByUserId = actorId,
                CreatedAtUtc = DateTime.UtcNow,
                Note = $"Desk request {req.ReferenceCode}"
            };
            dbContext.TrainerAssignments.Add(assignment);
            await dbContext.SaveChangesAsync(cancellationToken);

            var payment = new Payment
            {
                CustomerRecordId = req.CustomerRecordId,
                AmountPaid = req.FeeAmount,
                Currency = req.Currency,
                PaymentMethod = method,
                Status = PaymentStatus.Paid,
                TxRef = req.ReferenceCode,
                CreatedAtUtc = DateTime.UtcNow,
                PaidAtUtc = DateTime.UtcNow,
                ReceivedByUserId = actorId
            };
            dbContext.Payments.Add(payment);
            await dbContext.SaveChangesAsync(cancellationToken);

            req.Status = TrainerRequestStatus.Paid;
            req.ResolvedAtUtc = DateTime.UtcNow;
            req.ResolvedByUserId = actorId;
            req.ResultingAssignmentId = assignment.Id;
            req.ResultingPaymentId = payment.Id;

            var actorName = User.FindFirstValue(ClaimTypes.Name) ?? User.Identity?.Name ?? "Receptionist";
            auditLogger.Add(
                new AuditActor(actorId, actorName, Roles.Receptionist),
                action: "ConfirmTrainerRequest",
                targetType: "TrainerRequest",
                targetId: req.Id.ToString(),
                targetLabel: req.ReferenceCode,
                targetRole: Roles.Customer,
                details: $"Paid via {method} ({req.FeeAmount:0.00} {req.Currency})");

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(cancellationToken);
                return Problem(detail: "This request was already updated by another staff member.", statusCode: StatusCodes.Status409Conflict);
            }

            return Ok(new { referenceCode = req.ReferenceCode, status = req.Status.ToString() });
        });
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/trainer-requests/{id:int}/reject")]
    public async Task<IActionResult> RejectRequest(
        int id,
        RejectTrainerRequestDto body,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var req = await dbContext.TrainerRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (req is null)
        {
            return Problem(detail: "Trainer request not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (req.Status != TrainerRequestStatus.Pending)
        {
            return Problem(detail: "Only pending requests can be rejected.", statusCode: StatusCodes.Status409Conflict);
        }

        req.Status = TrainerRequestStatus.Rejected;
        req.ResolvedAtUtc = DateTime.UtcNow;
        req.ResolvedByUserId = actorId;
        req.RejectionReason = string.IsNullOrWhiteSpace(body.Reason) ? null : body.Reason.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new { referenceCode = req.ReferenceCode, status = req.Status.ToString() });
    }

    private async Task<int?> ResolveCustomerIdAsync(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await dbContext.CustomerRecords
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task ExpireStaleRequestsAsync(int? customerId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var query = dbContext.TrainerRequests
            .Where(r => r.Status == TrainerRequestStatus.Pending && r.ExpiresAtUtc <= now);

        if (customerId.HasValue)
        {
            query = query.Where(r => r.CustomerRecordId == customerId.Value);
        }

        var stale = await query.ToListAsync(cancellationToken);
        if (stale.Count > 0)
        {
            foreach (var r in stale)
            {
                r.Status = TrainerRequestStatus.Expired;
                r.ResolvedAtUtc = now;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
