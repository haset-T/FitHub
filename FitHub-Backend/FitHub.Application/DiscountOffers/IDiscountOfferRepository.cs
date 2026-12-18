using FitHub.Domain.Entities;

namespace FitHub.Application.DiscountOffers;

public enum AddOfferStatus
{
    Added,
    NameTaken,
    Overlap
}

public enum UpdateOfferStatus
{
    Updated,
    NotFound,
    Ended,
    RunningStartDateChanged,
    NameTaken,
    Overlap,
    InvalidPackage
}

public enum EndOfferStatus
{
    Ended,
    NotFound,
    NotRunning
}

public enum DeleteOfferStatus
{
    Deleted,
    NotFound,
    NotUpcoming
}

public record UpdateOfferRepoResult(UpdateOfferStatus Status, DiscountOffer? Offer = null);
public record EndOfferRepoResult(EndOfferStatus Status, DiscountOffer? Offer = null);

public interface IDiscountOfferRepository
{
    Task<List<MembershipPackage>> GetActivePackagesAsync(
        List<int> ids, CancellationToken cancellationToken);

    Task<AddOfferStatus> TryAddAsync(
        DiscountOffer offer, CancellationToken cancellationToken);

    Task<List<DiscountOffer>> GetAllAsync(
        string? statusFilter, DateOnly todayEthiopia, CancellationToken cancellationToken);

    Task<DiscountOffer?> GetByIdAsync(
        int id, CancellationToken cancellationToken);

    Task<UpdateOfferRepoResult> TryUpdateAsync(
        int id,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        List<DiscountOfferPackageRequest> packages,
        DateOnly todayEthiopia,
        CancellationToken cancellationToken);

    Task<EndOfferRepoResult> TryEndAsync(
        int id, DateOnly todayEthiopia, CancellationToken cancellationToken);

    Task<DeleteOfferStatus> TryDeleteAsync(
        int id, DateOnly todayEthiopia, CancellationToken cancellationToken);

    Task<DiscountOffer?> GetRunningOfferForPackageAsync(
        int membershipPackageId, DateOnly todayEthiopia, CancellationToken cancellationToken);
}
