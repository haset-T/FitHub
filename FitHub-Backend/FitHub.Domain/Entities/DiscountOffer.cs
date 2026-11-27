namespace FitHub.Domain.Entities;

public class DiscountOffer
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    public List<DiscountOfferPackage> Packages { get; set; } = new();
}