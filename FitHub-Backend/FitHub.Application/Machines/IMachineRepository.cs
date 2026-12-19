using FitHub.Domain.Entities;

namespace FitHub.Application.Machines;

public interface IMachineRepository
{
    Task<List<Machine>> GetActiveAsync(CancellationToken cancellationToken);
    Task<Machine?> GetActiveByIdAsync(int id, CancellationToken cancellationToken);
    Task<List<Machine>> GetAllAsync(CancellationToken cancellationToken);
    Task<Machine?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<bool> NormalizedNameExistsAsync(string normalizedName, int? excludeId, CancellationToken cancellationToken);
    Task<bool> AddAsync(Machine machine, CancellationToken cancellationToken);
    Task<bool> SaveAsync(CancellationToken cancellationToken);
}
