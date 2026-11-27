using FitHub.Domain.Entities;

namespace FitHub.Application.MembershipPackages;

public class MembershipPackageService(IMembershipPackageRepository repository)
{
    public async Task<List<MembershipPackageDto>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var packages = await repository.GetActiveAsync(cancellationToken);

        return packages
            .Select(p => new MembershipPackageDto(p.Id, p.Name, p.DurationInMonths, p.Price))
            .ToList();
    }

    // Returns null when the package name already exists
    public async Task<MembershipPackageDto?> CreateAsync(
        CreateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        if (await repository.NameExistsAsync(name, cancellationToken))
        {
            return null;
        }

        var package = new MembershipPackage
        {
            Name = name,
            DurationInMonths = request.DurationInMonths,
            Price = request.Price
        };

        if (!await repository.AddAsync(package, cancellationToken))
        {
            return null;
        }

        return new MembershipPackageDto(
            package.Id, package.Name, package.DurationInMonths, package.Price);
    }
}