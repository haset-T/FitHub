namespace FitHub.Application.Admin;

public record AdminCustomerListItemDto(
    int CustomerId,
    string FullName,
    string Phone,
    string? Email,
    string MembershipStatus,
    DateOnly? CurrentMembershipEndDate,
    int? DaysLeft,
    DateTime? FirstMembershipAtUtc);

public record AdminCustomerListResponseDto(
    IReadOnlyList<AdminCustomerListItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public record AdminCustomerProfileDto(
    int CustomerId,
    string FullName,
    string Phone,
    string? Email,
    DateTime? FirstMembershipAtUtc);

public record AdminCustomerMembershipDto(
    string PackageName,
    DateOnly StartDate,
    DateOnly EndDate,
    int? DaysLeft,
    string Status);

public record AdminCustomerPaymentDto(
    DateTime DateUtc,
    decimal Amount,
    string Status,
    string Method);

public record AdminCustomerDetailsDto(
    AdminCustomerProfileDto Profile,
    AdminCustomerMembershipDto? CurrentMembership,
    IReadOnlyList<AdminCustomerMembershipDto> MembershipHistory,
    IReadOnlyList<AdminCustomerPaymentDto> RecentPayments);
