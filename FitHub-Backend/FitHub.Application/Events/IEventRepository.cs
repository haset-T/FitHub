using FitHub.Domain.Entities;

namespace FitHub.Application.Events;

public interface IEventRepository
{
    Task<List<Event>> GetPublicAsync(DateTime nowEthiopia, CancellationToken cancellationToken);
    Task<Event?> GetPublicByIdAsync(int id, DateTime nowEthiopia, CancellationToken cancellationToken);
    Task<List<Event>> GetAllAsync(CancellationToken cancellationToken);
    Task<Event?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(Event ev, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    Task DeleteAsync(Event ev, CancellationToken cancellationToken);
}
