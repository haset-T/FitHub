using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public interface ICustomerMembershipRepository
{
    Task<bool> CustomerExistsAsync(int customerRecordId, CancellationToken cancellationToken);

    Task<MembershipPackage?> GetPackageByIdAsync(int membershipPackageId, CancellationToken cancellationToken);

    Task<bool> HasActiveOrOverlappingMembershipAsync(
        int customerRecordId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken);

    Task<bool> HasPaidDiscountUsageAsync(
        int customerRecordId,
        int discountOfferId,
        CancellationToken cancellationToken);

    Task AddAsync(CustomerMembership membership, Payment payment, CancellationToken cancellationToken);

    Task<bool> TryAddDiscountedAsync(
        CustomerMembership membership,
        Payment payment,
        int discountOfferId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerMembership>> GetByUserIdAsync(string userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerMembership>> GetRecentAsync(int page, int pageSize, CancellationToken cancellationToken);
}
