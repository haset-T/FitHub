namespace FitHub.Domain.Entities;

public enum PaymentMethod
{
    Cash = 0,
    BankTransfer = 1
}

public class Payment
{
    public int Id { get; set; }
    public int CustomerMembershipId { get; set; }
    public decimal AmountPaid { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public string ReceivedByUserId { get; set; } = string.Empty;

    public CustomerMembership CustomerMembership { get; set; } = null!;
}
