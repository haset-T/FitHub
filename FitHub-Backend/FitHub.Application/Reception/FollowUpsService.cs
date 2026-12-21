using FitHub.Application.DiscountOffers;
using FitHub.Application.PolicySettings;

namespace FitHub.Application.Reception;

public sealed class FollowUpsService(
    IFollowUpsRepository repository,
    IPolicySettingRepository policySettingRepository)
{
    public const int FollowUpExpiredDays = 30;
    public const int DefaultExpiringSoonDays = 7;

    private async Task<int> GetExpiringSoonDaysAsync(CancellationToken cancellationToken)
    {
        var def = PolicySettingDefaults.ByKey[PolicySettingDefaults.MembershipExpiringSoonDays];
        var settings = await policySettingRepository.GetAllAsync(cancellationToken);
        var raw = settings.FirstOrDefault(s => s.Key == PolicySettingDefaults.MembershipExpiringSoonDays)?.Value;

        if (int.TryParse(raw, out var parsed))
        {
            var min = def.MinInt ?? 1;
            var max = def.MaxInt ?? 90;
            return Math.Clamp(parsed, min, max);
        }

        return DefaultExpiringSoonDays;
    }

    public async Task<FollowUpSummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var expiringSoonDays = await GetExpiringSoonDaysAsync(cancellationToken);
        return await repository.GetSummaryAsync(today, expiringSoonDays, FollowUpExpiredDays, cancellationToken);
    }

    public async Task<FollowUpListPageDto> GetPagedAsync(
        string? tab,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var today = DiscountOfferService.TodayEthiopia();
        var expiringSoonDays = await GetExpiringSoonDaysAsync(cancellationToken);

        var normalizedTab = string.Equals(tab?.Trim(), "recentlyExpired", StringComparison.OrdinalIgnoreCase)
            ? "recentlyExpired"
            : "expiringSoon";

        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 50);

        return await repository.GetPagedAsync(
            normalizedTab,
            search,
            today,
            expiringSoonDays,
            FollowUpExpiredDays,
            safePage,
            safePageSize,
            cancellationToken);
    }
}
