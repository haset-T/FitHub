using FitHub.Application.PolicySettings;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public sealed class PolicySettingRepository(FitHubDbContext context) : IPolicySettingRepository
{
    public async Task<IReadOnlyList<PolicySetting>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await context.PolicySettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PolicySetting>> GetByKeysForUpdateAsync(
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return [];
        }

        return await context.PolicySettings
            .Where(s => keys.Contains(s.Key))
            .OrderBy(s => s.Key)
            .ToListAsync(cancellationToken);
    }

    public void Add(PolicySetting setting)
    {
        context.PolicySettings.Add(setting);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
