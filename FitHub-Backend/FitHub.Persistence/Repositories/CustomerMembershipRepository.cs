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
                (m.Status == CustomerMembershipStatus.Active || m.Status == CustomerMembershipStatus.Scheduled) &&
                m.StartDate <= endDate &&
                m.EndDate >= startDate,
                cancellationToken);
    }

    public async Task AddAsync(CustomerMembership membership, Payment payment, CancellationToken cancellationToken)
    {
        context.CustomerMemberships.Add(membership);
        payment.CustomerMembership = membership;
        context.Payments.Add(payment);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerMembership>> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return await context.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.MembershipPackage)
            .Where(m => m.CustomerRecord.UserId == userId)
            .OrderByDescending(m => m.StartDate)
            .ThenByDescending(m => m.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerMembership>> GetRecentAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        return await context.CustomerMemberships
            .AsNoTracking()
            .Include(m => m.CustomerRecord)
            .Include(m => m.MembershipPackage)
            .OrderByDescending(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }
}
