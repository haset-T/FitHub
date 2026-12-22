using FitHub.Domain.Entities;

namespace FitHub.Application.MembershipPackages;

public class MembershipPackageService(IMembershipPackageRepository repository)
{
    public async Task<List<MembershipPackageDto>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var packages = await repository.GetActiveAsync(cancellationToken);

        return packages
            .Select(p => new MembershipPackageDto(p.Id, p.Name, p.DurationInMonths, p.Price, p.FreezeDaysAllowed))
            .ToList();
    }

    public async Task<List<AdminMembershipPackageDto>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        var packages = await repository.GetAllAsync(cancellationToken);

        return packages.Select(ToAdminDto).ToList();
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
            Price = request.Price,
            FreezeDaysAllowed = request.FreezeDaysAllowed
        };

        if (!await repository.AddAsync(package, cancellationToken))
        {
            return null;
        }

        return new MembershipPackageDto(
            package.Id, package.Name, package.DurationInMonths, package.Price, package.FreezeDaysAllowed);
    }

    public async Task<UpdateMembershipPackageResult> UpdateAsync(
        int id,
        UpdateMembershipPackageRequest request,
        CancellationToken cancellationToken)
    {
        var package = await repository.GetByIdAsync(id, cancellationToken);

        if (package is null)
        {
            return new(UpdatePackageStatus.NotFound);
        }

        var name = request.Name.Trim();

        if (await repository.NameUsedByAnotherAsync(id, name, cancellationToken))
        {
            return new(UpdatePackageStatus.NameTaken);
        }

        package.Name = name;
        package.DurationInMonths = request.DurationInMonths;
        package.Price = request.Price;
        package.FreezeDaysAllowed = request.FreezeDaysAllowed;

        if (!await repository.SaveAsync(cancellationToken))
        {
            return new(UpdatePackageStatus.NameTaken);
        }

        return new(
            UpdatePackageStatus.Updated,
            new MembershipPackageDto(
                package.Id, package.Name, package.DurationInMonths, package.Price, package.FreezeDaysAllowed));
    }

    // Returns null when the package doesn't exist
    public async Task<AdminMembershipPackageDto?> SetActiveAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var package = await repository.GetByIdAsync(id, cancellationToken);

        if (package is null)
        {
            return null;
        }

        package.IsActive = isActive;
        await repository.SaveAsync(cancellationToken);

        return ToAdminDto(package);
    }

    private static AdminMembershipPackageDto ToAdminDto(MembershipPackage p) =>
        new(p.Id, p.Name, p.DurationInMonths, p.Price, p.IsActive, p.FreezeDaysAllowed);
}