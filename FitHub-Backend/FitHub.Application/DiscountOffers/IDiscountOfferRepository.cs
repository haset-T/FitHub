using FitHub.Domain.Entities;

namespace FitHub.Application.DiscountOffers;

public enum AddOfferStatus
{
    Added,
    NameTaken,
    Overlap
}

public interface IDiscountOfferRepository
{
    Task<List<MembershipPackage>> GetActivePackagesAsync(
        List<int> ids, CancellationToken cancellationToken);

    Task<AddOfferStatus> TryAddAsync(
        DiscountOffer offer, CancellationToken cancellationToken);
}