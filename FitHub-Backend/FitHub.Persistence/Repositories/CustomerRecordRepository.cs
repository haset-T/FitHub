using FitHub.Application.CustomerRecords;
using FitHub.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class CustomerRecordRepository(FitHubDbContext context) : ICustomerRecordRepository
{
    public Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken)
    {
        return context.CustomerRecords
            .AnyAsync(c => c.Phone == phone, cancellationToken);
    }

    public async Task<bool> AddAsync(
        CustomerRecord customer,
        CancellationToken cancellationToken,
        StaffAuditLog? auditLog = null)
    {
        if (auditLog is null)
        {
            context.CustomerRecords.Add(customer);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return false;
            }
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.CustomerRecords.Add(customer);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            auditLog.TargetUserId = customer.Id.ToString();
            context.StaffAuditLogs.Add(auditLog);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
    }

    public async Task<IReadOnlyList<CustomerRecord>> SearchByPhoneAsync(
        string phoneDigits,
        CancellationToken cancellationToken)
    {
        return await context.CustomerRecords
            .AsNoTracking()
            .Where(c => c.Phone.Contains(phoneDigits))
            .OrderBy(c => c.FullName)
            .Take(10)
            .ToListAsync(cancellationToken);
    }
}
