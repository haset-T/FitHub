using FitHub.Application.MembershipPackages;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace FitHub.Persistence.Repositories;

public class MembershipPackageRepository(FitHubDbContext context) : IMembershipPackageRepository
{
    public Task<List<MembershipPackage>> GetActiveAsync(CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.DurationInMonths)
            .ToListAsync(cancellationToken);
    }

    public Task<List<MembershipPackage>> GetAllAsync(CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AsNoTracking()
            .OrderBy(p => p.DurationInMonths)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<MembershipPackage?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public Task<bool> NameExistsAsync(string name, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AnyAsync(p => p.Name == name, cancellationToken);
    }

    public Task<bool> NameUsedByAnotherAsync(
        int id, string name, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AnyAsync(p => p.Id != id && p.Name == name, cancellationToken);
    }

    public Task<bool> AddAsync(MembershipPackage package, CancellationToken cancellationToken)
    {
        context.MembershipPackages.Add(package);

        return SaveAsync(cancellationToken);
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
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
}