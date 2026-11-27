namespace FitHub.Domain.Entities;

public class DiscountOfferPackage
{
    public int Id { get; set; }

    public int DiscountOfferId { get; set; }
    public DiscountOffer DiscountOffer { get; set; } = null!;

    public int MembershipPackageId { get; set; }
    public MembershipPackage MembershipPackage { get; set; } = null!;

    public decimal Percentage { get; set; }
}