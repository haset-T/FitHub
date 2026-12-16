namespace FitHub.Application.Payments;

public record InitializeOnlinePaymentRequest(
    int? MembershipPackageId,
    DateOnly? StartDate,
    IReadOnlyList<DateOnly>? DailyPassDates);

public record InitializeOnlinePaymentResponse(
    string CheckoutUrl,
    string TxRef);

public record VerifyOnlinePaymentRequest(string TxRef);

public record VerifyOnlinePaymentResponse(
    string Status,
    string Message,
    decimal? AmountPaid = null,
    string? Currency = null);
