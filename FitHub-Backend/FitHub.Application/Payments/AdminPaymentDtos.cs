namespace FitHub.Application.Payments;

public record AdminPaymentListItemDto(
    int Id,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    decimal AmountPaid,
    string Currency,
    string PaymentMethod,
    string Status,
    string DateEthiopia,
    string? TxRef);

public record AdminPaymentsPageDto(
    List<AdminPaymentListItemDto> Items,
    int TotalCount,
    decimal PaidTotalAmount,
    int PaidCount,
    int NeedsReviewCount,
    int Page,
    int PageSize);

public record AdminPaymentItemDto(
    string Name,
    string ItemType,
    int Quantity,
    decimal? OriginalUnitPrice,
    decimal? DiscountPercentage,
    decimal UnitPrice,
    decimal LineTotal,
    string? StartDate,
    string? DailyPassDatesCsv);

public record AdminPaymentDetailDto(
    int Id,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    decimal AmountPaid,
    string Currency,
    string PaymentMethod,
    string Status,
    string? TxRef,
    string CreatedAtEthiopia,
    string? PaidAtEthiopia,
    string? ReceivedBy,
    List<AdminPaymentItemDto> Items);

public record AdminPaymentQuery(
    FitHub.Domain.Entities.PaymentStatus? Status,
    FitHub.Domain.Entities.PaymentMethod? Method,
    DateTime? FromUtc,
    DateTime? ToUtcExclusive,
    string? Search,
    int Page,
    int PageSize);
