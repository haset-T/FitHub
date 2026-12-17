namespace FitHub.Application.DiscountOffers;

public record DiscountOfferAdminDto(
    int Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    List<DiscountOfferPackageDto> Packages);
