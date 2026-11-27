using FitHub.Domain.Entities;

namespace FitHub.Application.MembershipPackages;

public interface IMembershipPackageRepository
{
    Task<List<MembershipPackage>> GetActiveAsync(CancellationToken cancellationToken);

    Task<List<MembershipPackage>> GetAllAsync(CancellationToken cancellationToken);

    Task<MembershipPackage?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, CancellationToken cancellationToken);

    Task<bool> NameUsedByAnotherAsync(
        int id, string name, CancellationToken cancellationToken);

    // Returns false if the database refuses a duplicate name
    Task<bool> AddAsync(MembershipPackage package, CancellationToken cancellationToken);

    // Returns false if the database refuses a duplicate name
    Task<bool> SaveAsync(CancellationToken cancellationToken);
}