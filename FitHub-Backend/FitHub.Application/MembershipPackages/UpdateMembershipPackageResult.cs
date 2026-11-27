namespace FitHub.Application.MembershipPackages;

public enum UpdatePackageStatus
{
    Updated,
    NotFound,
    NameTaken
}

public record UpdateMembershipPackageResult(
    UpdatePackageStatus Status,
    MembershipPackageDto? Package = null);