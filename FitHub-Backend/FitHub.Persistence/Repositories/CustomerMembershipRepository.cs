using FitHub.Application.CustomerMemberships;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class CustomerMembershipRepository(FitHubDbContext context) : ICustomerMembershipRepository
{
    public Task<bool> CustomerExistsAsync(int customerRecordId, CancellationToken cancellationToken)
    {
        return context.CustomerRecords
            .AnyAsync(c => c.Id == customerRecordId, cancellationToken);
    }

    public Task<MembershipPackage?> GetPackageByIdAsync(int membershipPackageId, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == membershipPackageId, cancellationToken);
    }

    public Task<bool> HasActiveOrOverlappingMembershipAsync(
        int customerRecordId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        return context.CustomerMemberships
            .AnyAsync(m =>
                m.CustomerRecordId == customerRecordId &&
                m.Status == CustomerMembershipStatus.Active &&
                m.StartDate <= endDate &&
                m.EndDate >= startDate,
                cancellationToken);
    }

    public async Task AddAsync(CustomerMembership membership, CancellationToken cancellationToken)
    {
        context.CustomerMemberships.Add(membership);
        await context.SaveChangesAsync(cancellationToken);
    }
}
