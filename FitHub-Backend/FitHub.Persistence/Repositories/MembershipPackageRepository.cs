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

    public Task<bool> NameExistsAsync(string name, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AnyAsync(p => p.Name == name, cancellationToken);
    }

    public async Task<bool> AddAsync(MembershipPackage package, CancellationToken cancellationToken)
    {
        context.MembershipPackages.Add(package);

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