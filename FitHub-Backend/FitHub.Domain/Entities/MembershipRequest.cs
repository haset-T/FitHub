namespace FitHub.Domain.Entities;

public enum MembershipRequestStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
    Rejected = 3,
    Expired = 4
}

public class MembershipRequest
{
    public int Id { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public int CustomerRecordId { get; set; }
    public int MembershipPackageId { get; set; }
    public DateOnly RequestedStartDate { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? DiscountOfferId { get; set; }
    public string? DiscountOfferName { get; set; }
    public decimal FinalPrice { get; set; }
    public string Currency { get; set; } = "ETB";
    public MembershipRequestStatus Status { get; set; } = MembershipRequestStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolvedByUserId { get; set; }
    public string? RejectionReason { get; set; }
    public int? ResultingMembershipId { get; set; }
    public int? ResultingPaymentId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public MembershipPackage MembershipPackage { get; set; } = null!;
}
