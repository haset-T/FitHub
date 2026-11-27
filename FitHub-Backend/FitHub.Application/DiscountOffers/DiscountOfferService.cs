using FitHub.Domain.Entities;

namespace FitHub.Application.DiscountOffers;

public class DiscountOfferService(IDiscountOfferRepository repository)
{
    public async Task<CreateDiscountOfferResult> CreateAsync(
        CreateDiscountOfferRequest request,
        CancellationToken cancellationToken)
    {
        var startDate = request.StartDate!.Value;
        var endDate = request.EndDate!.Value;

        if (endDate < startDate)
        {
            return Fail("The end date can't be before the start date.");
        }

        if (request.Packages.Count == 0 || request.Packages.Any(p => p is null))
        {
            return Fail("Please select at least one package.");
        }

        if (request.Packages.Any(p => p.Percentage <= 0 || p.Percentage >= 100))
        {
            return Fail("Each percentage must be above 0 and below 100.");
        }

        if (request.Packages.Any(p => decimal.Round(p.Percentage, 2) != p.Percentage))
        {
            return Fail("A percentage can have at most 2 decimal places.");
        }

        var ids = request.Packages.Select(p => p.MembershipPackageId).ToList();

        if (ids.Distinct().Count() != ids.Count)
        {
            return Fail("A package can't appear twice in the same offer.");
        }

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

    private static CreateDiscountOfferResult Fail(string message) => new(null, message);
}