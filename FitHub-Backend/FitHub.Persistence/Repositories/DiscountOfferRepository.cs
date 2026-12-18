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

        await AcquireAppLockAsync(cancellationToken);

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

    public Task<List<DiscountOffer>> GetAllAsync(
        string? statusFilter, DateOnly todayEthiopia, CancellationToken cancellationToken)
    {
        IQueryable<DiscountOffer> query = context.DiscountOffers
            .AsNoTracking()
            .Include(o => o.Packages)
            .ThenInclude(p => p.MembershipPackage);

        query = statusFilter switch
        {
            "upcoming" => query.Where(o => todayEthiopia < o.StartDate),
            "running" => query.Where(o => o.StartDate <= todayEthiopia && o.EndDate >= todayEthiopia),
            "ended" => query.Where(o => todayEthiopia > o.EndDate),
            _ => query
        };

        return query
            .OrderByDescending(o => o.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<DiscountOffer?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return context.DiscountOffers
            .AsNoTracking()
            .Include(o => o.Packages)
            .ThenInclude(p => p.MembershipPackage)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public async Task<UpdateOfferRepoResult> TryUpdateAsync(
        int id,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        List<DiscountOfferPackageRequest> packages,
        DateOnly todayEthiopia,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken);

        await AcquireAppLockAsync(cancellationToken);

        var offer = await context.DiscountOffers
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (offer is null)
        {
            return new UpdateOfferRepoResult(UpdateOfferStatus.NotFound);
        }

        if (todayEthiopia > offer.EndDate)
        {
            return new UpdateOfferRepoResult(UpdateOfferStatus.Ended);
        }

        var isRunning = offer.StartDate <= todayEthiopia && todayEthiopia <= offer.EndDate;
        if (isRunning && startDate != offer.StartDate)
        {
            return new UpdateOfferRepoResult(UpdateOfferStatus.RunningStartDateChanged);
        }

        if (await context.DiscountOffers.AnyAsync(
                o => o.Id != id && o.Name == name, cancellationToken))
        {
            return new UpdateOfferRepoResult(UpdateOfferStatus.NameTaken);
        }

        var ids = packages.Select(p => p.MembershipPackageId).ToList();

        var overlaps = await context.DiscountOffers.AnyAsync(
            o => o.Id != id
                 && o.StartDate <= endDate
                 && o.EndDate >= startDate
                 && o.Packages.Any(p => ids.Contains(p.MembershipPackageId)),
            cancellationToken);

        if (overlaps)
        {
            return new UpdateOfferRepoResult(UpdateOfferStatus.Overlap);
        }

        // Existing linked packages may stay even if deactivated later; new ones must be active.
        var existingIds = offer.Packages.Select(p => p.MembershipPackageId).ToHashSet();
        var newIds = ids.Where(pid => !existingIds.Contains(pid)).ToList();

        if (newIds.Count > 0)
        {
            var activeNewCount = await context.MembershipPackages
                .AsNoTracking()
                .CountAsync(p => p.IsActive && newIds.Contains(p.Id), cancellationToken);

            if (activeNewCount != newIds.Count)
            {
                return new UpdateOfferRepoResult(UpdateOfferStatus.InvalidPackage);
            }
        }

        context.DiscountOfferPackages.RemoveRange(offer.Packages);
        offer.Name = name;
        offer.StartDate = startDate;
        offer.EndDate = endDate;
        offer.Packages = packages
            .Select(p => new DiscountOfferPackage
            {
                MembershipPackageId = p.MembershipPackageId,
                Percentage = p.Percentage
            })
            .ToList();

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var updated = await GetByIdAsync(id, cancellationToken);
        return new UpdateOfferRepoResult(UpdateOfferStatus.Updated, updated);
    }

    public async Task<EndOfferRepoResult> TryEndAsync(
        int id, DateOnly todayEthiopia, CancellationToken cancellationToken)
    {
        var offer = await context.DiscountOffers
            .Include(o => o.Packages)
            .ThenInclude(p => p.MembershipPackage)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (offer is null)
        {
            return new EndOfferRepoResult(EndOfferStatus.NotFound);
        }

        if (todayEthiopia < offer.StartDate || todayEthiopia > offer.EndDate)
        {
            return new EndOfferRepoResult(EndOfferStatus.NotRunning);
        }

        // Today stays the last day of the offer, so a running offer ends after today.
        offer.EndDate = todayEthiopia;
        await context.SaveChangesAsync(cancellationToken);

        return new EndOfferRepoResult(EndOfferStatus.Ended, offer);
    }

    public async Task<DeleteOfferStatus> TryDeleteAsync(
        int id, DateOnly todayEthiopia, CancellationToken cancellationToken)
    {
        var offer = await context.DiscountOffers
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (offer is null)
        {
            return DeleteOfferStatus.NotFound;
        }

        if (todayEthiopia >= offer.StartDate)
        {
            return DeleteOfferStatus.NotUpcoming;
        }

        context.DiscountOfferPackages.RemoveRange(offer.Packages);
        context.DiscountOffers.Remove(offer);
        await context.SaveChangesAsync(cancellationToken);

        return DeleteOfferStatus.Deleted;
    }

    public Task<DiscountOffer?> GetRunningOfferForPackageAsync(
        int membershipPackageId, DateOnly todayEthiopia, CancellationToken cancellationToken)
    {
        return context.DiscountOffers
            .AsNoTracking()
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(
                o => o.StartDate <= todayEthiopia
                     && o.EndDate >= todayEthiopia
                     && o.Packages.Any(p => p.MembershipPackageId == membershipPackageId),
                cancellationToken);
    }

    private Task AcquireAppLockAsync(CancellationToken cancellationToken)
    {
        return context.Database.ExecuteSqlRawAsync(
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
    }
}
