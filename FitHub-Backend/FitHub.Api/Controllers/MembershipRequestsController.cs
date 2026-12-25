using System.Security.Claims;
using System.Security.Cryptography;
using FitHub.Api.Identity;
using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;
using FitHub.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Api.Controllers;

public sealed record CustomerMembershipQuoteDto(
    int MembershipPackageId,
    string PackageName,
    int DurationInMonths,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal OriginalPrice,
    decimal? DiscountPercentage,
    decimal FinalPrice,
    string? DiscountOfferName,
    string? DiscountMessage,
    string Currency,
    bool HasOverlap);

public sealed record CreateMembershipRequestDto(
    int MembershipPackageId,
    DateOnly? StartDate);

public sealed record MembershipRequestItemDto(
    int Id,
    string ReferenceCode,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    int MembershipPackageId,
    string PackageName,
    DateOnly RequestedStartDate,
    decimal OriginalPrice,
    decimal? DiscountPercentage,
    string? DiscountOfferName,
    decimal FinalPrice,
    string Currency,
    string Status,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? ResolvedAtUtc,
    string? RejectionReason);

public sealed record ReceptionMembershipRequestsResponseDto(
    int PendingCount,
    IReadOnlyList<MembershipRequestItemDto> Items);

public sealed record ConfirmMembershipRequestDto([property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))] PaymentMethod PaymentMethod);

public sealed record RejectMembershipRequestDto(string? Reason);

[ApiController]
public class MembershipRequestsController(
    FitHubDbContext dbContext,
    IDiscountOfferRepository discountOfferRepository,
    IPolicySettingRepository policySettingRepository,
    IAuditLogger auditLogger) : ControllerBase
{
    private const int RequestExpiryDays = 3;

    // ─── Customer Endpoints ───────────────────────────────────────────────

    [Authorize(Roles = Roles.Customer)]
    [HttpGet("api/customers/me/membership-quote")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<CustomerMembershipQuoteDto>> GetMyQuote(
        [FromQuery] int membershipPackageId,
        [FromQuery] DateOnly? startDate = null,
        CancellationToken cancellationToken = default)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var package = await dbContext.MembershipPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == membershipPackageId, cancellationToken);

        if (package is null)
        {
            return Problem(detail: "Membership package not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!package.IsActive)
        {
            return Problem(detail: "This membership package is no longer active.", statusCode: StatusCodes.Status400BadRequest);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var effectiveStart = startDate ?? today;
        if (effectiveStart < today)
        {
            return Problem(detail: "Start date cannot be in the past.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (effectiveStart > today.AddDays(30))
        {
            return Problem(detail: "Start date cannot be more than 30 days from today.", statusCode: StatusCodes.Status400BadRequest);
        }

        var endDate = effectiveStart.AddMonths(package.DurationInMonths).AddDays(-1);
        var hasOverlap = await HasOverlapAsync(customerId.Value, effectiveStart, endDate, cancellationToken);

        var (finalPrice, discountPct, _, offerName, discountMsg) =
            await EvaluateDiscountAsync(package, effectiveStart, today, cancellationToken);

        return Ok(new CustomerMembershipQuoteDto(
            package.Id,
            package.Name,
            package.DurationInMonths,
            effectiveStart,
            endDate,
            package.Price,
            discountPct,
            finalPrice,
            offerName,
            discountMsg,
            "ETB",
            hasOverlap));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpGet("api/customers/me/membership-requests")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<MembershipRequestItemDto>>> GetMyRequests(
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Ok(Array.Empty<MembershipRequestItemDto>());
        }

        await ExpireStaleRequestsAsync(customerId.Value, cancellationToken);

        var items = await dbContext.MembershipRequests
            .AsNoTracking()
            .Include(r => r.CustomerRecord)
            .Include(r => r.MembershipPackage)
            .Where(r => r.CustomerRecordId == customerId.Value)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => ToDto(r))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/customers/me/membership-requests")]
    public async Task<ActionResult<MembershipRequestItemDto>> CreateMyRequest(
        CreateMembershipRequestDto request,
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        // 1. Mark any expired pending requests first so they never block the customer.
        await ExpireStaleRequestsAsync(customerId.Value, cancellationToken);

        var hasPending = await dbContext.MembershipRequests
            .AsNoTracking()
            .AnyAsync(r => r.CustomerRecordId == customerId.Value && r.Status == MembershipRequestStatus.Pending, cancellationToken);

        if (hasPending)
        {
            return Problem(
                detail: "You already have a pending desk payment request. Cancel it first to create a new one.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var package = await dbContext.MembershipPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.MembershipPackageId, cancellationToken);

        if (package is null)
        {
            return Problem(detail: "Membership package not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!package.IsActive)
        {
            return Problem(detail: "This membership package is no longer active.", statusCode: StatusCodes.Status400BadRequest);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var startDate = request.StartDate ?? today;
        if (startDate < today)
        {
            return Problem(detail: "Start date cannot be in the past.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (startDate > today.AddDays(30))
        {
            return Problem(detail: "Start date cannot be more than 30 days from today.", statusCode: StatusCodes.Status400BadRequest);
        }

        var endDate = startDate.AddMonths(package.DurationInMonths).AddDays(-1);
        if (await HasOverlapAsync(customerId.Value, startDate, endDate, cancellationToken))
        {
            return Problem(
                detail: "You already have an active or overlapping membership for those dates.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var (finalPrice, discountPct, offerId, offerName, _) =
            await EvaluateDiscountAsync(package, startDate, today, cancellationToken);

        var now = DateTime.UtcNow;
        var entity = new MembershipRequest
        {
            ReferenceCode = GenerateReferenceCode(),
            CustomerRecordId = customerId.Value,
            MembershipPackageId = package.Id,
            RequestedStartDate = startDate,
            OriginalPrice = package.Price,
            DiscountPercentage = discountPct,
            DiscountOfferId = offerId,
            DiscountOfferName = offerName,
            FinalPrice = finalPrice,
            Currency = "ETB",
            Status = MembershipRequestStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(RequestExpiryDays)
        };

        dbContext.MembershipRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var loaded = await dbContext.MembershipRequests
            .AsNoTracking()
            .Include(r => r.CustomerRecord)
            .Include(r => r.MembershipPackage)
            .FirstAsync(r => r.Id == entity.Id, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToDto(loaded));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost("api/customers/me/membership-requests/{id:int}/cancel")]
    public async Task<ActionResult<MembershipRequestItemDto>> CancelMyRequest(
        int id,
        CancellationToken cancellationToken)
    {
        var customerId = await ResolveCustomerIdAsync(cancellationToken);
        if (customerId is null)
        {
            return Problem(detail: "Customer record not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var req = await dbContext.MembershipRequests
            .Include(r => r.CustomerRecord)
            .Include(r => r.MembershipPackage)
            .FirstOrDefaultAsync(r => r.Id == id && r.CustomerRecordId == customerId.Value, cancellationToken);

        if (req is null)
        {
            return Problem(detail: "Membership request not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (req.Status != MembershipRequestStatus.Pending)
        {
            return Problem(detail: "Only pending requests can be cancelled.", statusCode: StatusCodes.Status400BadRequest);
        }

        req.Status = MembershipRequestStatus.Cancelled;
        req.ResolvedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(ToDto(req));
    }

    // ─── Receptionist Endpoints ───────────────────────────────────────────

    [Authorize(Roles = Roles.Receptionist)]
    [HttpGet("api/reception/membership-requests")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<ReceptionMembershipRequestsResponseDto>> GetReceptionRequests(
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        await ExpireStaleRequestsAsync(null, cancellationToken);

        var pendingCount = await dbContext.MembershipRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == MembershipRequestStatus.Pending, cancellationToken);

        var query = dbContext.MembershipRequests
            .AsNoTracking()
            .Include(r => r.CustomerRecord)
            .Include(r => r.MembershipPackage)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<MembershipRequestStatus>(status, ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(r => r.Status == parsedStatus);
        }

        var trimmed = search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(trimmed))
        {
            query = query.Where(r =>
                r.ReferenceCode.ToLower().Contains(trimmed) ||
                r.CustomerRecord.FullName.ToLower().Contains(trimmed) ||
                r.CustomerRecord.Phone.ToLower().Contains(trimmed));
        }

        var items = await query
            .OrderBy(r => r.Status == MembershipRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(r => r.CreatedAtUtc)
            .Take(100)
            .Select(r => ToDto(r))
            .ToListAsync(cancellationToken);

        return Ok(new ReceptionMembershipRequestsResponseDto(pendingCount, items));
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/membership-requests/{id:int}/confirm")]
    public async Task<ActionResult<MembershipRequestItemDto>> ConfirmRequest(
        int id,
        ConfirmMembershipRequestDto body,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        if (body.PaymentMethod != PaymentMethod.Cash && body.PaymentMethod != PaymentMethod.BankTransfer)
        {
            return Problem(
                detail: "Payment method must be Cash or Bank Transfer.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<MembershipRequestItemDto>>(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var req = await dbContext.MembershipRequests
                .Include(r => r.CustomerRecord)
                .Include(r => r.MembershipPackage)
                .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

            if (req is null)
            {
                return Problem(detail: "Membership request not found.", statusCode: StatusCodes.Status404NotFound);
            }

            if (req.Status == MembershipRequestStatus.Pending && req.ExpiresAtUtc <= DateTime.UtcNow)
            {
                req.Status = MembershipRequestStatus.Expired;
                req.ResolvedAtUtc = DateTime.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return Problem(detail: "This request has expired.", statusCode: StatusCodes.Status409Conflict);
            }

            if (req.Status != MembershipRequestStatus.Pending)
            {
                return Problem(
                    detail: $"This request is already {req.Status}.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            var today = DiscountOfferService.TodayEthiopia();
            var startDate = req.RequestedStartDate < today ? today : req.RequestedStartDate;
            var endDate = startDate.AddMonths(req.MembershipPackage.DurationInMonths).AddDays(-1);

            // Re-check overlap right before charging.
            if (await HasOverlapAsync(req.CustomerRecordId, startDate, endDate, cancellationToken))
            {
                return Problem(
                    detail: "This customer already has an active or overlapping membership. Do not charge.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            var freezePolicyKey = req.MembershipPackage.DurationInMonths >= 3
                ? PolicySettingDefaults.FreezeDays3MonthsPlus
                : PolicySettingDefaults.FreezeDays1Month;
            var defaultFreezeDays = req.MembershipPackage.DurationInMonths >= 3 ? 30 : 7;
            var storedPolicy = await policySettingRepository.GetAllAsync(cancellationToken);
            var rawFreezeDays = storedPolicy.FirstOrDefault(s => s.Key == freezePolicyKey)?.Value;
            var freezeDaysAllowed = int.TryParse(rawFreezeDays, out var parsedFreezeDays) && parsedFreezeDays >= 0
                ? parsedFreezeDays
                : defaultFreezeDays;

            var membership = new CustomerMembership
            {
                CustomerRecordId = req.CustomerRecordId,
                MembershipPackageId = req.MembershipPackageId,
                StartDate = startDate,
                EndDate = endDate,
                Status = startDate > today ? CustomerMembershipStatus.Scheduled : CustomerMembershipStatus.Active,
                FreezeDaysAllowed = freezeDaysAllowed,
                FreezeDaysUsed = 0,
                CreatedAtUtc = DateTime.UtcNow
            };
            dbContext.CustomerMemberships.Add(membership);
            await dbContext.SaveChangesAsync(cancellationToken);

            var payment = new Payment
            {
                CustomerRecordId = req.CustomerRecordId,
                CustomerMembershipId = membership.Id,
                AmountPaid = req.FinalPrice,
                Currency = req.Currency,
                PaymentMethod = body.PaymentMethod,
                Status = PaymentStatus.Paid,
                TxRef = req.ReferenceCode,
                CreatedAtUtc = DateTime.UtcNow,
                PaidAtUtc = DateTime.UtcNow,
                ReceivedByUserId = actorId
            };
            payment.Items.Add(new PaymentItem
            {
                ItemType = PaymentItemType.Membership,
                MembershipPackageId = req.MembershipPackageId,
                StartDate = startDate,
                OriginalUnitPrice = req.DiscountOfferId.HasValue ? req.OriginalPrice : null,
                DiscountPercentage = req.DiscountPercentage,
                DiscountOfferId = req.DiscountOfferId,
                UnitPrice = req.FinalPrice,
                Quantity = 1,
                LineTotal = req.FinalPrice
            });
            dbContext.Payments.Add(payment);
            await dbContext.SaveChangesAsync(cancellationToken);

            req.Status = MembershipRequestStatus.Paid;
            req.ResolvedAtUtc = DateTime.UtcNow;
            req.ResolvedByUserId = actorId;
            req.ResultingMembershipId = membership.Id;
            req.ResultingPaymentId = payment.Id;

            var actorName = User.FindFirstValue(ClaimTypes.Name) ?? User.Identity?.Name ?? "Receptionist";
            auditLogger.Add(
                new AuditActor(actorId, actorName, Roles.Receptionist),
                action: "ConfirmMembershipRequest",
                targetType: "MembershipRequest",
                targetId: req.Id.ToString(),
                targetLabel: req.ReferenceCode,
                targetRole: Roles.Customer,
                details: $"{req.MembershipPackage.Name} paid via {body.PaymentMethod} ({req.FinalPrice:0.00} {req.Currency})");

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(cancellationToken);
                return Problem(
                    detail: "This request was already updated by another staff member.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            return Ok(ToDto(req));
        });
    }

    [Authorize(Roles = Roles.Receptionist)]
    [HttpPost("api/reception/membership-requests/{id:int}/reject")]
    public async Task<ActionResult<MembershipRequestItemDto>> RejectRequest(
        int id,
        RejectMembershipRequestDto body,
        CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actorId))
        {
            return Unauthorized();
        }

        var req = await dbContext.MembershipRequests
            .Include(r => r.CustomerRecord)
            .Include(r => r.MembershipPackage)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (req is null)
        {
            return Problem(detail: "Membership request not found.", statusCode: StatusCodes.Status404NotFound);
        }

        if (req.Status != MembershipRequestStatus.Pending)
        {
            return Problem(detail: "Only pending requests can be rejected.", statusCode: StatusCodes.Status409Conflict);
        }

        req.Status = MembershipRequestStatus.Rejected;
        req.ResolvedAtUtc = DateTime.UtcNow;
        req.ResolvedByUserId = actorId;
        req.RejectionReason = string.IsNullOrWhiteSpace(body.Reason) ? null : body.Reason.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);
        return Ok(ToDto(req));
    }

    // ─── Helpers ──────────────────────────────────────────────────────────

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
        var query = dbContext.MembershipRequests
            .Where(r => r.Status == MembershipRequestStatus.Pending && r.ExpiresAtUtc <= now);

        if (customerId.HasValue)
        {
            query = query.Where(r => r.CustomerRecordId == customerId.Value);
        }

        var stale = await query.ToListAsync(cancellationToken);
        if (stale.Count > 0)
        {
            foreach (var r in stale)
            {
                r.Status = MembershipRequestStatus.Expired;
                r.ResolvedAtUtc = now;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private Task<bool> HasOverlapAsync(
        int customerId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        return dbContext.CustomerMemberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.CustomerRecordId == customerId &&
                m.Status != CustomerMembershipStatus.Cancelled &&
                m.StartDate <= endDate &&
                m.EndDate >= startDate,
                cancellationToken);
    }

    private async Task<(decimal FinalPrice, decimal? DiscountPct, int? OfferId, string? OfferName, string? Message)> EvaluateDiscountAsync(
        MembershipPackage package,
        DateOnly startDate,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var offer = await discountOfferRepository.GetRunningOfferForPackageAsync(package.Id, today, cancellationToken);
        if (offer is null)
        {
            return (package.Price, null, null, null, null);
        }

        if (!DiscountOfferService.IsStartDateInDiscountWindow(startDate, today))
        {
            return (
                package.Price,
                null,
                null,
                null,
                "This offer applies to memberships starting this month or next month. The regular price applies.");
        }

        var pkgOffer = offer.Packages.First(p => p.MembershipPackageId == package.Id);
        var finalPrice = DiscountOfferService.CalculateDiscountedPrice(package.Price, pkgOffer.Percentage);
        return (finalPrice, pkgOffer.Percentage, offer.Id, offer.Name, null);
    }

    private static string GenerateReferenceCode()
    {
        var digits = RandomNumberGenerator.GetInt32(100000, 999999);
        return $"MR-{digits}";
    }

    private static MembershipRequestItemDto ToDto(MembershipRequest r) => new(
        r.Id,
        r.ReferenceCode,
        r.CustomerRecordId,
        r.CustomerRecord.FullName,
        r.CustomerRecord.Phone,
        r.MembershipPackageId,
        r.MembershipPackage.Name,
        r.RequestedStartDate,
        r.OriginalPrice,
        r.DiscountPercentage,
        r.DiscountOfferName,
        r.FinalPrice,
        r.Currency,
        r.Status.ToString(),
        r.CreatedAtUtc,
        r.ExpiresAtUtc,
        r.ResolvedAtUtc,
        r.RejectionReason);
}
