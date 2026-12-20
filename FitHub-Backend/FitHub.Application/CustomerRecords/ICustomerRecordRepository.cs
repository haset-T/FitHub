using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerRecords;

public interface ICustomerRecordRepository
{
    Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken);

    // Returns false if the database refuses a duplicate phone
    Task<bool> AddAsync(CustomerRecord customer, CancellationToken cancellationToken, StaffAuditLog? auditLog = null);

    Task<IReadOnlyList<CustomerRecord>> SearchByPhoneAsync(string phoneDigits, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerRecord>> SearchByNameAsync(string name, CancellationToken cancellationToken);
}
