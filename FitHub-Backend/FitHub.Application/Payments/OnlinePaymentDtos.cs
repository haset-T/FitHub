namespace FitHub.Application.Payments;

public record InitializeOnlinePaymentRequest(
    int? MembershipPackageId,
    DateOnly? StartDate,
    IReadOnlyList<DateOnly>? DailyPassDates);

public record InitializeOnlinePaymentResponse(
    string CheckoutUrl,
    string TxRef,
    decimal? OriginalPrice = null,
    decimal? DiscountPercentage = null,
    decimal? FinalPrice = null,
    string? DiscountOfferName = null,
    string? DiscountMessage = null);

public record VerifyOnlinePaymentRequest(string TxRef);

public record VerifyOnlinePaymentResponse(
    string Status,
    string Message,
    decimal? AmountPaid = null,
    string? Currency = null);
