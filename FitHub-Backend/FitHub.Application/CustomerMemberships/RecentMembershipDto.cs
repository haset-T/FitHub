using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public record RecentMembershipDto(
    int Id,
    int CustomerRecordId,
    string CustomerFullName,
    string CustomerPhone,
    string PackageName,
    DateOnly StartDate,
    DateOnly EndDate,
    CustomerMembershipStatus Status);
