namespace FitHub.Application.MembershipPackages;

public record MembershipPackageDto(
    int Id,
    string Name,
    int DurationInMonths,
    decimal Price);