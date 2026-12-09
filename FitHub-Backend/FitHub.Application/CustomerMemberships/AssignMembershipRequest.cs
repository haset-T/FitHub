namespace FitHub.Application.CustomerMemberships;

public record AssignMembershipRequest(
    int CustomerRecordId,
    int MembershipPackageId,
    DateOnly? StartDate = null);
