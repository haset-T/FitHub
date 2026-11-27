namespace FitHub.Application.DiscountOffers;

public record DiscountOfferDto(
    int Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    List<DiscountOfferPackageDto> Packages);

public record DiscountOfferPackageDto(
    int MembershipPackageId,
    string PackageName,
    decimal Percentage);