using FitHub.Application.Machines;
using FitHub.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class MachineRepository(FitHubDbContext context) : IMachineRepository
{
    public Task<List<Machine>> GetActiveAsync(CancellationToken cancellationToken)
    {
        return context.Machines
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.MuscleGroup)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<Machine?> GetActiveByIdAsync(int id, CancellationToken cancellationToken)
    {
        return context.Machines
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id && m.IsActive, cancellationToken);
    }

    public Task<List<Machine>> GetAllAsync(CancellationToken cancellationToken)
    {
        return context.Machines
            .AsNoTracking()
            .OrderBy(m => m.MuscleGroup)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<Machine?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return context.Machines
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
    }

    public Task<bool> NormalizedNameExistsAsync(
        string normalizedName,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        return context.Machines.AnyAsync(
            m => m.NormalizedName == normalizedName && (!excludeId.HasValue || m.Id != excludeId.Value),
            cancellationToken);
    }

    public Task<bool> AddAsync(Machine machine, CancellationToken cancellationToken)
    {
        context.Machines.Add(machine);
        return SaveAsync(cancellationToken);
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return false;
        }
    }
}
