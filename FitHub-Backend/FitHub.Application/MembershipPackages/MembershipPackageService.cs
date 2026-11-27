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
}