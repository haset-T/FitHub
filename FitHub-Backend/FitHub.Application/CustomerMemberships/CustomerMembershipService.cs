using System.Globalization;
using FitHub.Application.Admin;
using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public enum AssignMembershipStatus
{
    Created,
    CustomerNotFound,
    PackageNotFound,
    PackageInactive,
    OverlappingMembership,
    StartDateInPast
}

public record AssignMembershipResult(
    AssignMembershipStatus Status,
    CustomerMembershipDto? Membership = null);

public enum QuoteMembershipStatus
{
    Ok,
    CustomerNotFound,
    PackageNotFound,
    PackageInactive,
    StartDateInPast
}

public record QuoteMembershipResult(
    QuoteMembershipStatus Status,
    MembershipQuoteDto? Quote = null);

internal record EvaluatedDiscount(
    decimal? OriginalPrice,
    decimal? DiscountPercentage,
    decimal? FinalPrice,
    int? DiscountOfferId,
    string? DiscountOfferName,
    string? DiscountMessage);

public class CustomerMembershipService(
    ICustomerMembershipRepository repository,
    IDiscountOfferRepository discountOfferRepository,
    IPolicySettingRepository policySettingRepository,
    IAuditLogger auditLogger)
{
    public async Task<AssignMembershipResult> AssignAsync(
        AssignMembershipRequest request,
        string receivedByUserId,
        CancellationToken cancellationToken,
        AuditActor? actor = null)
    {
        if (!await repository.CustomerExistsAsync(request.CustomerRecordId, cancellationToken))
        {
            return new(AssignMembershipStatus.CustomerNotFound);
        }

        var package = await repository.GetPackageByIdAsync(request.MembershipPackageId, cancellationToken);
        if (package is null)
        {
            return new(AssignMembershipStatus.PackageNotFound);
        }

        if (!package.IsActive)
        {
            return new(AssignMembershipStatus.PackageInactive);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var startDate = request.StartDate ?? today;

        if (startDate < today)
        {
            return new(AssignMembershipStatus.StartDateInPast);
        }

        // The end date is the last day the member can use
        var endDate = startDate.AddMonths(package.DurationInMonths).AddDays(-1);

        if (await repository.HasActiveOrOverlappingMembershipAsync(
            request.CustomerRecordId,
            startDate,
            endDate,
            cancellationToken))
        {
            return new(AssignMembershipStatus.OverlappingMembership);
        }

        var status = startDate > today
            ? CustomerMembershipStatus.Scheduled
            : CustomerMembershipStatus.Active;

        var freezePolicyKey = package.DurationInMonths >= 3
            ? PolicySettingDefaults.FreezeDays3MonthsPlus
            : PolicySettingDefaults.FreezeDays1Month;
        var defaultFreezeDays = package.DurationInMonths >= 3 ? 30 : 7;
        var storedPolicy = await policySettingRepository.GetAllAsync(cancellationToken);
        var rawFreezeDays = storedPolicy
            .FirstOrDefault(s => s.Key == freezePolicyKey)?.Value;
        var freezeDaysAllowed = int.TryParse(rawFreezeDays, out var parsedFreezeDays) && parsedFreezeDays >= 0
            ? parsedFreezeDays
            : defaultFreezeDays;

        var membership = new CustomerMembership
        {
            CustomerRecordId = request.CustomerRecordId,
            MembershipPackageId = request.MembershipPackageId,
            StartDate = startDate,
            EndDate = endDate,
            Status = status,
            FreezeDaysAllowed = freezeDaysAllowed,
            FreezeDaysUsed = 0,
            CreatedAtUtc = DateTime.UtcNow
        };

        var item = new PaymentItem
        {
            ItemType = PaymentItemType.Membership,
            MembershipPackageId = package.Id,
            StartDate = startDate,
            UnitPrice = package.Price,
            Quantity = 1,
            LineTotal = package.Price
        };

        var discount = await EvaluateDiscountAsync(
            request.CustomerRecordId,
            package,
            startDate,
            today,
            checkPaidUsage: false,
            cancellationToken);

        decimal? originalPrice = discount.OriginalPrice;
        decimal? discountPercentage = discount.DiscountPercentage;
        decimal? finalPrice = discount.FinalPrice;
        string? discountOfferName = discount.DiscountOfferName;
        string? discountMessage = discount.DiscountMessage;

        if (discount.DiscountOfferId.HasValue && discount.FinalPrice.HasValue)
        {
            item.OriginalUnitPrice = discount.OriginalPrice;
            item.DiscountPercentage = discount.DiscountPercentage;
            item.DiscountOfferId = discount.DiscountOfferId;
            item.UnitPrice = discount.FinalPrice.Value;
            item.LineTotal = discount.FinalPrice.Value;
        }

        var payment = new Payment
        {
            CustomerRecordId = request.CustomerRecordId,
            AmountPaid = item.LineTotal,
            Currency = "ETB",
            PaymentMethod = request.PaymentMethod,
            Status = PaymentStatus.Paid,
            CreatedAtUtc = DateTime.UtcNow,
            PaidAtUtc = DateTime.UtcNow,
            ReceivedByUserId = receivedByUserId,
            Items = [item]
        };

        var customerName = actor is null
            ? null
            : await repository.GetCustomerNameByIdAsync(request.CustomerRecordId, cancellationToken);

        if (item.DiscountOfferId.HasValue)
        {
            var discountedAudit = actor is null
                ? null
                : BuildSellMembershipAudit(actor, request.CustomerRecordId, customerName, package.Name, payment.AmountPaid, payment.PaymentMethod, discountOfferName);

            var saved = await repository.TryAddDiscountedAsync(
                membership, payment, item.DiscountOfferId.Value, cancellationToken, discountedAudit);

            if (!saved)
            {
                var regularPrice = item.OriginalUnitPrice!.Value;
                payment.AmountPaid = regularPrice;
                item.UnitPrice = regularPrice;
                item.LineTotal = regularPrice;
                item.OriginalUnitPrice = null;
                item.DiscountPercentage = null;
                item.DiscountOfferId = null;

                originalPrice = null;
                discountPercentage = null;
                finalPrice = null;
                discountOfferName = null;
                discountMessage = "You already used this offer. The regular price applies.";

                var regularAudit = actor is null
                    ? null
                    : BuildSellMembershipAudit(actor, request.CustomerRecordId, customerName, package.Name, payment.AmountPaid, payment.PaymentMethod, null);

                await repository.AddAsync(membership, payment, cancellationToken, regularAudit);
            }
        }
        else
        {
            var regularAudit = actor is null
                ? null
                : BuildSellMembershipAudit(actor, request.CustomerRecordId, customerName, package.Name, payment.AmountPaid, payment.PaymentMethod, null);

            await repository.AddAsync(membership, payment, cancellationToken, regularAudit);
        }

        return new(
            AssignMembershipStatus.Created,
            new CustomerMembershipDto(
                membership.Id,
                membership.CustomerRecordId,
                membership.MembershipPackageId,
                membership.StartDate,
                membership.EndDate,
                membership.Status,
                payment.AmountPaid,
                payment.PaymentMethod,
                originalPrice,
                discountPercentage,
                finalPrice,
                discountOfferName,
                discountMessage));
    }

    private StaffAuditLog BuildSellMembershipAudit(
        AuditActor actor,
        int customerRecordId,
        string? customerName,
        string packageName,
        decimal amountPaid,
        PaymentMethod paymentMethod,
        string? discountOfferName)
    {
        var methodWord = paymentMethod switch
        {
            PaymentMethod.BankTransfer => "Bank transfer",
            PaymentMethod.Cash => "Cash",
            _ => paymentMethod.ToString()
        };

        var label = string.IsNullOrWhiteSpace(customerName) ? "Customer" : customerName.Trim();
        var details = $"{label} - {packageName} membership, {amountPaid.ToString("0.00", CultureInfo.InvariantCulture)} ETB, {methodWord}";
        if (!string.IsNullOrWhiteSpace(discountOfferName))
        {
            details += $", offer {discountOfferName.Trim()}";
        }

        return auditLogger.CreateEntry(
            actor,
            action: "SellMembership",
            targetType: "Customer",
            targetId: customerRecordId.ToString(CultureInfo.InvariantCulture),
            targetLabel: label,
            details: details);
    }

    public async Task<QuoteMembershipResult> GetQuoteAsync(
        int customerRecordId,
        int membershipPackageId,
        DateOnly? startDate,
        CancellationToken cancellationToken)
    {
        if (!await repository.CustomerExistsAsync(customerRecordId, cancellationToken))
        {
            return new(QuoteMembershipStatus.CustomerNotFound);
        }

        var package = await repository.GetPackageByIdAsync(membershipPackageId, cancellationToken);
        if (package is null)
        {
            return new(QuoteMembershipStatus.PackageNotFound);
        }

        if (!package.IsActive)
        {
            return new(QuoteMembershipStatus.PackageInactive);
        }

        var today = DiscountOfferService.TodayEthiopia();
        var effectiveStartDate = startDate ?? today;

        if (effectiveStartDate < today)
        {
            return new(QuoteMembershipStatus.StartDateInPast);
        }

        var discount = await EvaluateDiscountAsync(
            customerRecordId,
            package,
            effectiveStartDate,
            today,
            checkPaidUsage: true,
            cancellationToken);

        return new(
            QuoteMembershipStatus.Ok,
            new MembershipQuoteDto(
                package.Price,
                discount.OriginalPrice,
                discount.DiscountPercentage,
                discount.FinalPrice,
                discount.DiscountOfferName,
                discount.DiscountMessage));
    }

    private async Task<EvaluatedDiscount> EvaluateDiscountAsync(
        int customerRecordId,
        MembershipPackage package,
        DateOnly startDate,
        DateOnly today,
        bool checkPaidUsage,
        CancellationToken cancellationToken)
    {
        var runningOffer = await discountOfferRepository.GetRunningOfferForPackageAsync(
            package.Id, today, cancellationToken);

        if (runningOffer is null)
        {
            return new(null, null, null, null, null, null);
        }

        if (!DiscountOfferService.IsStartDateInDiscountWindow(startDate, today))
        {
            return new(
                null,
                null,
                null,
                null,
                null,
                "This offer applies to memberships starting this month or next month. The regular price applies.");
        }

        if (checkPaidUsage &&
            await repository.HasPaidDiscountUsageAsync(customerRecordId, runningOffer.Id, cancellationToken))
        {
            return new(
                null,
                null,
                null,
                null,
                null,
                "You already used this offer. The regular price applies.");
        }

        var offerPackage = runningOffer.Packages.First(p => p.MembershipPackageId == package.Id);
        var discounted = DiscountOfferService.CalculateDiscountedPrice(package.Price, offerPackage.Percentage);

        return new(
            package.Price,
            offerPackage.Percentage,
            discounted,
            runningOffer.Id,
            runningOffer.Name,
            null);
    }

    public async Task<IReadOnlyList<MyMembershipDto>> GetMyMembershipsAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var memberships = await repository.GetByUserIdAsync(userId, cancellationToken);

        var today = DiscountOfferService.TodayEthiopia();

        return memberships.Select(m =>
        {
            int? daysLeft = m.Status == CustomerMembershipStatus.Active
                ? Math.Max(0, m.EndDate.DayNumber - today.DayNumber + 1)
                : null;

            int? daysUntilStart = m.Status == CustomerMembershipStatus.Scheduled
                ? Math.Max(0, m.StartDate.DayNumber - today.DayNumber)
                : null;

            return new MyMembershipDto(
                m.Id,
                m.MembershipPackage.Name,
                m.StartDate,
                m.EndDate,
                m.Status,
                daysLeft,
                daysUntilStart);
        }).ToList();
    }

    public async Task<IReadOnlyList<RecentMembershipDto>> GetRecentAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var memberships = await repository.GetRecentAsync(page, pageSize, cancellationToken);

        return memberships.Select(m => new RecentMembershipDto(
            m.Id,
            m.CustomerRecordId,
            m.CustomerRecord.FullName,
            m.CustomerRecord.Phone,
            m.MembershipPackage.Name,
            m.StartDate,
            m.EndDate,
            m.Status)).ToList();
    }
}