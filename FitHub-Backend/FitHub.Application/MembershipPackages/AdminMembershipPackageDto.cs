namespace FitHub.Application.MembershipPackages;

public record AdminMembershipPackageDto(
    int Id,
    string Name,
    int DurationInMonths,
    decimal Price,
    bool IsActive);