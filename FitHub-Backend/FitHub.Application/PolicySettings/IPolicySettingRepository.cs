using FitHub.Domain.Entities;

namespace FitHub.Application.PolicySettings;

public interface IPolicySettingRepository
{
    Task<IReadOnlyList<PolicySetting>> GetAllAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PolicySetting>> GetByKeysForUpdateAsync(
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken);
    void Add(PolicySetting setting);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
