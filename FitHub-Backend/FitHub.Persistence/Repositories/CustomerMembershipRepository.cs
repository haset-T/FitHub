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

    public Task<string?> GetCustomerNameByIdAsync(int customerRecordId, CancellationToken cancellationToken)
    {
        return context.CustomerRecords
            .AsNoTracking()
            .Where(c => c.Id == customerRecordId)
            .OrderBy(c => c.Id)
            .Select(c => c.FullName)
            .FirstOrDefaultAsync(cancellationToken);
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

    public Task<bool> HasPaidDiscountUsageAsync(
        int customerRecordId,
        int discountOfferId,
        CancellationToken cancellationToken)
    {
        return context.PaymentItems.AnyAsync(
            i => i.DiscountOfferId == discountOfferId
                 && i.Payment.CustomerRecordId == customerRecordId
                 && i.Payment.Status == PaymentStatus.Paid,
            cancellationToken);
    }

    public async Task AddAsync(
        CustomerMembership membership,
        Payment payment,
        CancellationToken cancellationToken,
        StaffAuditLog? auditLog = null)
    {
        context.CustomerMemberships.Add(membership);
        payment.CustomerMembership = membership;
        context.Payments.Add(payment);
        if (auditLog is not null)
        {
            context.StaffAuditLogs.Add(auditLog);
        }
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddDiscountedAsync(
        CustomerMembership membership,
        Payment payment,
        int discountOfferId,
        CancellationToken cancellationToken,
        StaffAuditLog? auditLog = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var resource = $"FitHub.DiscountUse.{payment.CustomerRecordId}.{discountOfferId}";
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = {resource},
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock discount usage.', 1;
            """,
            cancellationToken);

        var alreadyUsed = await HasPaidDiscountUsageAsync(
            payment.CustomerRecordId,
            discountOfferId,
            cancellationToken);

        if (alreadyUsed)
        {
            return false;
        }

        payment.CustomerMembership = membership;
        context.Payments.Add(payment);
        if (auditLog is not null)
        {
            context.StaffAuditLogs.Add(auditLog);
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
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
