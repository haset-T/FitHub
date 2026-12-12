namespace FitHub.Application.Reception;

public record ReceptionDashboardDto(
    int NewMembershipsToday,
    decimal MoneyReceivedToday,
    int ExpiringIn7Days);
