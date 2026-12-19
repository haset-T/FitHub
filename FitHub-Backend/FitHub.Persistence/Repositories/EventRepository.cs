using FitHub.Application.Events;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class EventRepository(FitHubDbContext context) : IEventRepository
{
    public Task<List<Event>> GetPublicAsync(DateTime nowEthiopia, CancellationToken cancellationToken)
    {
        return context.Events
            .AsNoTracking()
            .Where(e => e.EndsAt > nowEthiopia)
            .OrderBy(e => e.StartsAt)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Event?> GetPublicByIdAsync(int id, DateTime nowEthiopia, CancellationToken cancellationToken)
    {
        return context.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.EndsAt > nowEthiopia, cancellationToken);
    }

    public Task<List<Event>> GetAllAsync(CancellationToken cancellationToken)
    {
        return context.Events
            .AsNoTracking()
            .OrderByDescending(e => e.StartsAt)
            .ThenByDescending(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Event?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return context.Events
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task AddAsync(Event ev, CancellationToken cancellationToken)
    {
        context.Events.Add(ev);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Event ev, CancellationToken cancellationToken)
    {
        context.Events.Remove(ev);
        await context.SaveChangesAsync(cancellationToken);
    }
}
