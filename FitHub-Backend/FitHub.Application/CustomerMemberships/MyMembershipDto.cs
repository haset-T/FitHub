using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public record MyMembershipDto(
    int Id,
    string PackageName,
    DateOnly StartDate,
    DateOnly EndDate,
    CustomerMembershipStatus Status,
    int? DaysLeft,
    int? DaysUntilStart);
