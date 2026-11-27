namespace FitHub.Application.DailyPasses;

public class DailyPassSettingService(IDailyPassSettingRepository repository)
{
    public async Task<DailyPriceDto?> GetAsync(CancellationToken cancellationToken)
    {
        var price = await repository.GetPriceAsync(cancellationToken);

        return price is null ? null : new DailyPriceDto(price.Value);
    }

    // Returns null when the price has more than 2 decimal places
    public async Task<DailyPriceDto?> SetAsync(
        SetDailyPriceRequest request,
        CancellationToken cancellationToken)
    {
        if (decimal.Round(request.Price, 2) != request.Price)
        {
            return null;
        }

        await repository.SetPriceAsync(request.Price, cancellationToken);

        return new DailyPriceDto(request.Price);
    }
}