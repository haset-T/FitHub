namespace FitHub.Application.Admin;

public class AdminCustomersService(IAdminCustomersRepository repository)
{
    private static readonly TimeSpan EthiopiaOffset = TimeSpan.FromHours(3);

    public Task<AdminCustomerListResponseDto> GetCustomersAsync(
        string? search,
        string status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var today = GetEthiopiaToday();
        return repository.GetCustomersAsync(search, status, page, pageSize, today, cancellationToken);
    }

    public Task<AdminCustomerDetailsDto?> GetCustomerDetailsAsync(
        int customerId,
        CancellationToken cancellationToken)
    {
        var today = GetEthiopiaToday();
        return repository.GetCustomerDetailsAsync(customerId, today, cancellationToken);
    }

    private static DateOnly GetEthiopiaToday()
    {
        var nowEthiopia = DateTime.UtcNow + EthiopiaOffset;
        return DateOnly.FromDateTime(nowEthiopia);
    }
}
