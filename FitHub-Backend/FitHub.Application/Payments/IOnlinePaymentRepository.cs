using FitHub.Domain.Entities;

namespace FitHub.Application.Payments;

public enum AtomicCompleteStatus
{
    Completed,
    AlreadyProcessed,
    PaidNeedsReview
}

public interface IOnlinePaymentRepository
{
    Task<CustomerRecord?> GetCustomerByUserIdAsync(string userId, CancellationToken cancellationToken);
    Task<MembershipPackage?> GetPackageByIdAsync(int packageId, CancellationToken cancellationToken);
    Task<decimal?> GetDailyPassPriceAsync(CancellationToken cancellationToken);

    Task<bool> HasActiveOrOverlappingMembershipAsync(
        int customerRecordId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken);

    Task<bool> HasExistingDailyPassesAsync(
        int customerRecordId,
        IReadOnlyCollection<DateOnly> dates,
        CancellationToken cancellationToken);

    Task AddPendingPaymentAsync(Payment payment, CancellationToken cancellationToken);

    Task<bool> TryAddPendingDiscountedPaymentAsync(
        Payment payment,
        int discountOfferId,
        CancellationToken cancellationToken);

    Task<Payment?> GetPaymentByTxRefForCustomerAsync(
        string txRef,
        int customerRecordId,
        CancellationToken cancellationToken);

    Task MarkFailedIfPendingAsync(int paymentId, CancellationToken cancellationToken);

    Task<AtomicCompleteStatus> CompletePaymentAtomicallyAsync(
        int paymentId,
        DateTime paidAtUtc,
        DateOnly todayEthiopia,
        CancellationToken cancellationToken);
}
