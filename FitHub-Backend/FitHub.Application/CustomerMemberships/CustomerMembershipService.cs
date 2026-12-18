using FitHub.Application.DiscountOffers;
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

public class CustomerMembershipService(
    ICustomerMembershipRepository repository,
    IDiscountOfferRepository discountOfferRepository)
{
    public async Task<AssignMembershipResult> AssignAsync(
        AssignMembershipRequest request,
        string receivedByUserId,
        CancellationToken cancellationToken)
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

        var membership = new CustomerMembership
        {
            CustomerRecordId = request.CustomerRecordId,
            MembershipPackageId = request.MembershipPackageId,
            StartDate = startDate,
            EndDate = endDate,
            Status = status,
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

        decimal? originalPrice = null;
        decimal? discountPercentage = null;
        decimal? finalPrice = null;
        string? discountOfferName = null;
        string? discountMessage = null;

        var runningOffer = await discountOfferRepository.GetRunningOfferForPackageAsync(
            package.Id, today, cancellationToken);
        if (runningOffer is not null)
        {
            if (!DiscountOfferService.IsStartDateInDiscountWindow(startDate, today))
            {
                discountMessage = "This offer applies to memberships starting this month or next month. The regular price applies.";
            }
            else
            {
                var offerPackage = runningOffer.Packages.First(p => p.MembershipPackageId == package.Id);
                var discounted = DiscountOfferService.CalculateDiscountedPrice(package.Price, offerPackage.Percentage);
                originalPrice = package.Price;
                discountPercentage = offerPackage.Percentage;
                finalPrice = discounted;
                discountOfferName = runningOffer.Name;

                item.OriginalUnitPrice = package.Price;
                item.DiscountPercentage = offerPackage.Percentage;
                item.DiscountOfferId = runningOffer.Id;
                item.UnitPrice = discounted;
                item.LineTotal = discounted;
            }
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

        if (item.DiscountOfferId.HasValue)
        {
            var saved = await repository.TryAddDiscountedAsync(
                membership, payment, item.DiscountOfferId.Value, cancellationToken);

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

                await repository.AddAsync(membership, payment, cancellationToken);
            }
        }
        else
        {
            await repository.AddAsync(membership, payment, cancellationToken);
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