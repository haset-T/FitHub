namespace FitHub.Application.Payments;

public interface IAdminPaymentRepository
{
    Task<AdminPaymentsPageDto> GetPagedAsync(AdminPaymentQuery query, CancellationToken cancellationToken);
    Task<AdminPaymentDetailDto?> GetDetailByIdAsync(int id, CancellationToken cancellationToken);
}
