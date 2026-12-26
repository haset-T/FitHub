using FitHub.Domain.Entities;

namespace FitHub.Application.DiscountOffers;

public record DiscountOfferActionResult<T>(
    T? Value,
    string? Error = null,
    int StatusCode = 200);

public record ActivePackageDiscountDto(
    int MembershipPackageId,
    string OfferName,
    decimal Percentage,
    DateOnly EndDate);

public class DiscountOfferService(IDiscountOfferRepository repository)
{
    public async Task<CreateDiscountOfferResult> CreateAsync(
        CreateDiscountOfferRequest request,
        CancellationToken cancellationToken)
    {
        var startDate = request.StartDate!.Value;
        var endDate = request.EndDate!.Value;

        var validationError = ValidateDatesAndPackages(startDate, endDate, request.Packages);
        if (validationError is not null)
        {
            return Fail(validationError);
        }

        var ids = request.Packages.Select(p => p.MembershipPackageId).ToList();
        var packages = await repository.GetActivePackagesAsync(ids, cancellationToken);

        if (packages.Count != ids.Count)
        {
            return Fail("One of the selected packages isn't available.");
        }

        var offer = new DiscountOffer
        {
            Name = request.Name.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Packages = request.Packages
                .Select(p => new DiscountOfferPackage
                {
                    MembershipPackageId = p.MembershipPackageId,
                    Percentage = p.Percentage
                })
                .ToList()
        };

        var status = await repository.TryAddAsync(offer, cancellationToken);

        if (status == AddOfferStatus.NameTaken)
        {
            return new CreateDiscountOfferResult(
                null,
                "An offer with this name already exists 😊 Please choose a different name.",
                IsConflict: true);
        }

        if (status == AddOfferStatus.Overlap)
        {
            return new CreateDiscountOfferResult(
                null,
                "Another offer already includes one of these packages during these dates.",
                IsConflict: true);
        }

        var names = packages.ToDictionary(p => p.Id, p => p.Name);

        return new CreateDiscountOfferResult(new DiscountOfferDto(
            offer.Id,
            offer.Name,
            offer.StartDate,
            offer.EndDate,
            offer.Packages
                .Select(p => new DiscountOfferPackageDto(
                    p.MembershipPackageId,
                    names[p.MembershipPackageId],
                    p.Percentage))
                .ToList()));
    }

    public async Task<DiscountOfferActionResult<List<DiscountOfferAdminDto>>> GetAllAsync(
        string? status,
        CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(status) ? "all" : status.Trim().ToLowerInvariant();
        if (normalized is not ("all" or "upcoming" or "running" or "ended"))
        {
            return new(null, "Status must be all, upcoming, running, or ended.", 400);
        }

        var today = TodayEthiopia();
        var offers = await repository.GetAllAsync(normalized, today, cancellationToken);
        return new(offers.Select(o => ToAdminDto(o, today)).ToList());
    }

    public async Task<List<ActivePackageDiscountDto>> GetActivePublicAsync(
        CancellationToken cancellationToken)
    {
        var today = TodayEthiopia();
        var offers = await repository.GetAllAsync("running", today, cancellationToken);

        return offers
            .SelectMany(o => o.Packages.Select(p => new ActivePackageDiscountDto(
                p.MembershipPackageId,
                o.Name,
                p.Percentage,
                o.EndDate)))
            .ToList();
    }

    public async Task<DiscountOfferActionResult<DiscountOfferAdminDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var offer = await repository.GetByIdAsync(id, cancellationToken);
        if (offer is null)
        {
            return new(null, "This discount offer was not found.", 404);
        }

        return new(ToAdminDto(offer, TodayEthiopia()));
    }

    public async Task<DiscountOfferActionResult<DiscountOfferAdminDto>> UpdateAsync(
        int id,
        UpdateDiscountOfferRequest request,
        CancellationToken cancellationToken)
    {
        var startDate = request.StartDate!.Value;
        var endDate = request.EndDate!.Value;

        var validationError = ValidateDatesAndPackages(startDate, endDate, request.Packages);
        if (validationError is not null)
        {
            return new(null, validationError, 400);
        }

        var today = TodayEthiopia();
        var result = await repository.TryUpdateAsync(
            id,
            request.Name.Trim(),
            startDate,
            endDate,
            request.Packages,
            today,
            cancellationToken);

        return result.Status switch
        {
            UpdateOfferStatus.NotFound => new(null, "This discount offer was not found.", 404),
            UpdateOfferStatus.Ended => new(null, "An ended offer cannot be edited.", 409),
            UpdateOfferStatus.RunningStartDateChanged => new(null, "The start date of a running offer cannot be changed.", 400),
            UpdateOfferStatus.NameTaken => new(null, "An offer with this name already exists. Please choose a different name.", 409),
            UpdateOfferStatus.Overlap => new(null, "Another offer already includes one of these packages during these dates.", 409),
            UpdateOfferStatus.InvalidPackage => new(null, "One of the selected packages isn't available.", 400),
            _ => new(ToAdminDto(result.Offer!, today))
        };
    }

    public async Task<DiscountOfferActionResult<DiscountOfferAdminDto>> EndAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var today = TodayEthiopia();
        var result = await repository.TryEndAsync(id, today, cancellationToken);

        return result.Status switch
        {
            EndOfferStatus.NotFound => new(null, "This discount offer was not found.", 404),
            EndOfferStatus.NotRunning => new(null, "Only a running offer can be ended. Delete an upcoming offer instead.", 409),
            _ => new(ToAdminDto(result.Offer!, today))
        };
    }

    public async Task<DiscountOfferActionResult<bool>> DeleteAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await repository.TryDeleteAsync(id, TodayEthiopia(), cancellationToken);

        return result switch
        {
            DeleteOfferStatus.NotFound => new(false, "This discount offer was not found.", 404),
            DeleteOfferStatus.NotUpcoming => new(false, "Only an upcoming offer can be deleted. End a running offer instead.", 409),
            _ => new(true, StatusCode: 204)
        };
    }

    private static string? ValidateDatesAndPackages(
        DateOnly startDate,
        DateOnly endDate,
        List<DiscountOfferPackageRequest> packages)
    {
        if (endDate < startDate)
        {
            return "The end date can't be before the start date.";
        }

        if (packages.Count == 0 || packages.Any(p => p is null))
        {
            return "Please select at least one package.";
        }

        if (packages.Any(p => p.Percentage <= 0 || p.Percentage >= 100))
        {
            return "Each percentage must be above 0 and below 100.";
        }

        if (packages.Any(p => decimal.Round(p.Percentage, 2) != p.Percentage))
        {
            return "A percentage can have at most 2 decimal places.";
        }

        var ids = packages.Select(p => p.MembershipPackageId).ToList();
        if (ids.Distinct().Count() != ids.Count)
        {
            return "A package can't appear twice in the same offer.";
        }

        return null;
    }

    public static DateOnly TodayEthiopia() =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    public static bool IsStartDateInDiscountWindow(DateOnly startDate, DateOnly todayEthiopia)
    {
        var nextMonth = todayEthiopia.AddMonths(1);
        var maxDate = new DateOnly(
            nextMonth.Year,
            nextMonth.Month,
            DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        return startDate >= todayEthiopia && startDate <= maxDate;
    }

    public static decimal CalculateDiscountedPrice(decimal originalPrice, decimal percentage) =>
        Math.Round(originalPrice * (100m - percentage) / 100m, 2, MidpointRounding.AwayFromZero);

    private static string ComputeStatus(DiscountOffer offer, DateOnly today)
    {
        if (today < offer.StartDate)
        {
            return "upcoming";
        }
        if (today > offer.EndDate)
        {
            return "ended";
        }
        return "running";
    }

    private static DiscountOfferAdminDto ToAdminDto(DiscountOffer offer, DateOnly today) =>
        new(
            offer.Id,
            offer.Name,
            offer.StartDate,
            offer.EndDate,
            ComputeStatus(offer, today),
            offer.Packages
                .Select(p => new DiscountOfferPackageDto(
                    p.MembershipPackageId,
                    p.MembershipPackage?.Name ?? string.Empty,
                    p.Percentage))
                .ToList());

    private static CreateDiscountOfferResult Fail(string message) => new(null, message);
}
