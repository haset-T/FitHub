namespace FitHub.Application.DailyPasses;

public interface IDailyPassSettingRepository
{
	// Returns null when no price has been set
	Task<decimal?> GetPriceAsync(CancellationToken cancellationToken);

	Task SetPriceAsync(decimal price, CancellationToken cancellationToken);
}