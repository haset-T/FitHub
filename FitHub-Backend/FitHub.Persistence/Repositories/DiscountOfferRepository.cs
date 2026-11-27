using FitHub.Application.DiscountOffers;
using FitHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence.Repositories;

public class DiscountOfferRepository(FitHubDbContext context) : IDiscountOfferRepository
{
    public Task<List<MembershipPackage>> GetActivePackagesAsync(
        List<int> ids, CancellationToken cancellationToken)
    {
        return context.MembershipPackages
            .AsNoTracking()
            .Where(p => p.IsActive && ids.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<AddOfferStatus> TryAddAsync(
        DiscountOffer offer, CancellationToken cancellationToken)
    {
        await using var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken);

        // Only one request at a time can pass this point
        await context.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = N'FitHub.DiscountOffers',
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock discount offers.', 1;
            """,
            cancellationToken);

        // Is the name already used?
        if (await context.DiscountOffers.AnyAsync(
                o => o.Name == offer.Name, cancellationToken))
        {
            return AddOfferStatus.NameTaken;
        }

        var ids = offer.Packages.Select(p => p.MembershipPackageId).ToList();

        // Does another offer have the same package on these dates?
        var overlaps = await context.DiscountOffers.AnyAsync(
            o => o.StartDate <= offer.EndDate
                 && o.EndDate >= offer.StartDate
                 && o.Packages.Any(p => ids.Contains(p.MembershipPackageId)),
            cancellationToken);

        if (overlaps)
        {
            return AddOfferStatus.Overlap;
        }

        context.DiscountOffers.Add(offer);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AddOfferStatus.Added;
    }
}