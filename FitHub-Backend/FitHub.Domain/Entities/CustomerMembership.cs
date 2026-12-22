namespace FitHub.Domain.Entities;

public enum CustomerMembershipStatus
{
    Active = 0,
    Expired = 1,
    Cancelled = 2,
    Scheduled = 3
}

public class CustomerMembership
{
    public const int MinFreezeDays = 3;

    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public int MembershipPackageId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public CustomerMembershipStatus Status { get; set; } = CustomerMembershipStatus.Active;
    public int FreezeDaysAllowed { get; set; } = 0;
    public int FreezeDaysUsed { get; set; } = 0;
    public byte[] RowVersion { get; set; } = [];
    public DateTime? CreatedAtUtc { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public MembershipPackage MembershipPackage { get; set; } = null!;
}
