namespace FitHub.Application.DiscountOffers;

public record CreateDiscountOfferResult(
    DiscountOfferDto? Offer,
    string? Error = null,
    bool IsConflict = false);