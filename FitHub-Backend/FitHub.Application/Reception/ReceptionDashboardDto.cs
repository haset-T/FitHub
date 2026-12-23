namespace FitHub.Application.Reception;

public record ExpiringMembershipItemDto(
    int CustomerRecordId,
    string CustomerName,
    string PackageName,
    string Phone,
    DateOnly EndDate,
    int DaysLeft);

public record ReceptionDashboardDto(
    int NewMembershipsToday,
    decimal MoneyReceivedToday,
    int ExpiringIn7Days,
    IReadOnlyList<ExpiringMembershipItemDto> ExpiringSoon);
