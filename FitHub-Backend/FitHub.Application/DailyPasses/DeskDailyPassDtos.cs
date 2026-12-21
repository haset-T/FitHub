using FitHub.Domain.Entities;

namespace FitHub.Application.DailyPasses;

public sealed record DailyPassConfigDto(
    decimal UnitPrice,
    DateOnly Today,
    DateOnly MaxDate,
    int DaysAheadLimit,
    int MaxDatesPerPurchase,
    int MaxDatesPerSale,
    int WindowDays);

public sealed record DeskDailyPassQuoteDto(
    decimal UnitPrice,
    int Count,
    decimal TotalAmount,
    IReadOnlyList<DateOnly> Dates);

public sealed record SellDailyPassRequest(
    int CustomerRecordId,
    List<DateOnly> Dates,
    PaymentMethod PaymentMethod);

public sealed record SellDailyPassResponse(
    int PaymentId,
    int CustomerRecordId,
    string CustomerName,
    string CustomerPhone,
    decimal UnitPrice,
    IReadOnlyList<DateOnly> Dates,
    decimal TotalAmount,
    string PaymentMethod,
    DateTime SoldAtUtc);

public sealed record CustomerDailyPassDatesDto(
    int CustomerRecordId,
    IReadOnlyList<DateOnly> Dates);

public sealed record DeskDailyPassListItemDto(
    int Id,
    int PaymentId,
    int CustomerRecordId,
    string CustomerName,
    string CustomerPhone,
    DateOnly PassDate,
    string Status,
    string PaymentMethod,
    decimal UnitPrice,
    DateTime CreatedAtUtc);

public sealed record DeskDailyPassListPageDto(
    IReadOnlyList<DeskDailyPassListItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    DateOnly Today);

public sealed record DeskDailyPassSummaryDto(
    int PassesToday,
    int UpcomingPasses,
    int SoldTodayCount,
    decimal RevenueToday,
    DateOnly Today);

public sealed record CustomerBasicInfo(
    int Id,
    string FullName,
    string Phone);

public enum DeskDailyPassSaleStatus
{
    Created,
    CustomerNotFound,
    DailyPassUnavailable,
    InvalidDates,
    InvalidPaymentMethod,
    DuplicateDailyPass,
    OverlappingMembership
}

public sealed record DeskDailyPassSaleResult(
    DeskDailyPassSaleStatus Status,
    SellDailyPassResponse? Response = null,
    string? ErrorMessage = null);

public interface IDeskDailyPassRepository
{
    Task<CustomerBasicInfo?> GetCustomerByIdAsync(int customerRecordId, CancellationToken cancellationToken);

    Task<IReadOnlyList<DateOnly>> GetCustomerPassDatesFromAsync(
        int customerRecordId,
        DateOnly fromDate,
        CancellationToken cancellationToken);

    Task<(bool Success, int PaymentId, string? ConflictReason)> TryCreateDeskSaleAsync(
        int customerRecordId,
        IReadOnlyList<DateOnly> orderedDates,
        decimal unitPrice,
        PaymentMethod paymentMethod,
        string receivedByUserId,
        DateTime nowUtc,
        StaffAuditLog? auditLog,
        CancellationToken cancellationToken);

    Task<DeskDailyPassListPageDto> GetPagedAsync(
        string filter,
        string? search,
        DateOnly today,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<DeskDailyPassSummaryDto> GetSummaryAsync(
        DateOnly today,
        DateTime todayStartUtc,
        DateTime tomorrowStartUtc,
        CancellationToken cancellationToken);
}
