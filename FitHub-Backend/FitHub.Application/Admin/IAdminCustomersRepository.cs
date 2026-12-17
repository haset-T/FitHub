namespace FitHub.Application.Admin;

public interface IAdminCustomersRepository
{
    Task<AdminCustomerListResponseDto> GetCustomersAsync(
        string? search,
        string status,
        int page,
        int pageSize,
        DateOnly today,
        CancellationToken cancellationToken);

    Task<AdminCustomerDetailsDto?> GetCustomerDetailsAsync(
        int customerId,
        DateOnly today,
        CancellationToken cancellationToken);
}
