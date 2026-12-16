namespace FitHub.Domain.Entities;

public enum PaymentMethod
{
    Cash = 0,
    BankTransfer = 1,
    Chapa = 2
}

public enum PaymentStatus
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    PaidNeedsReview = 3
}

public class Payment
{
    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public int? CustomerMembershipId { get; set; }
    public decimal AmountPaid { get; set; }
    public string Currency { get; set; } = "ETB";
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? TxRef { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? ReceivedByUserId { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public CustomerMembership? CustomerMembership { get; set; }
    public ICollection<PaymentItem> Items { get; set; } = new List<PaymentItem>();
}
