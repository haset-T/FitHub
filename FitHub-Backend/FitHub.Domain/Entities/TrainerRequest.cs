namespace FitHub.Domain.Entities;

public enum TrainerRequestStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
    Rejected = 3,
    Expired = 4
}

public class TrainerRequest
{
    public int Id { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public int CustomerRecordId { get; set; }
    public int TrainerProfileId { get; set; }
    public DateOnly RequestedStartDate { get; set; }
    public DateOnly PeriodEndDate { get; set; }
    public decimal FeeAmount { get; set; }
    public string Currency { get; set; } = "ETB";
    public TrainerRequestStatus Status { get; set; } = TrainerRequestStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolvedByUserId { get; set; }
    public string? RejectionReason { get; set; }
    public int? ResultingAssignmentId { get; set; }
    public int? ResultingPaymentId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public TrainerProfile TrainerProfile { get; set; } = null!;
}
