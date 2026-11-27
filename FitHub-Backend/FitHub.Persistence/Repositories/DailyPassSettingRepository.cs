using FitHub.Application.DailyPasses;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class DailyPassSettingRepository(FitHubDbContext context) : IDailyPassSettingRepository
{
    public Task<decimal?> GetPriceAsync(CancellationToken cancellationToken)
    {
        return context.DailyPassSettings
            .Select(s => (decimal?)s.Price)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task SetPriceAsync(decimal price, CancellationToken cancellationToken)
    {
        var setting = await context.DailyPassSettings
            .SingleOrDefaultAsync(cancellationToken);

        if (setting is null)
        {
            context.DailyPassSettings.Add(new DailyPassSetting { Id = 1, Price = price });
        }
        else
        {
            setting.Price = price;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}