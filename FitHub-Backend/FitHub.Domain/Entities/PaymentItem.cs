namespace FitHub.Domain.Entities;

public enum PaymentItemType
{
    Membership = 0,
    DailyPass = 1
}

public class PaymentItem
{
    public int Id { get; set; }
    public int PaymentId { get; set; }
    public PaymentItemType ItemType { get; set; }
    public int? MembershipPackageId { get; set; }
    public DateOnly? StartDate { get; set; }
    public string? DailyPassDatesCsv { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? OriginalUnitPrice { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? DiscountOfferId { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }

    public Payment Payment { get; set; } = null!;
    public DiscountOffer? DiscountOffer { get; set; }
}
