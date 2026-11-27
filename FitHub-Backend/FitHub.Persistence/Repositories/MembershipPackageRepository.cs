using FitHub.Application.MembershipPackages;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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
}