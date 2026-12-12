using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public record CustomerMembershipDto(
    int Id,
    int CustomerRecordId,
    int MembershipPackageId,
    DateOnly StartDate,
    DateOnly EndDate,
    CustomerMembershipStatus Status,
    decimal AmountPaid,
    PaymentMethod PaymentMethod);
