using FitHub.Domain.Entities;

namespace FitHub.Application.MembershipPackages;

public interface IMembershipPackageRepository
{
    Task<List<MembershipPackage>> GetActiveAsync(CancellationToken cancellationToken);
}