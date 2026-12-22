namespace FitHub.Domain.Entities;

public class MembershipFreeze
{
    public int Id { get; set; }
    public int CustomerMembershipId { get; set; }
    public DateOnly StartDate { get; set; }
    public int PlannedDays { get; set; }
    public DateOnly EndDate { get; set; }
    public int? ActualDaysUsed { get; set; }
    public DateTime? UnfrozenAtUtc { get; set; }
    public string? Reason { get; set; }
    public string FrozenByUserId { get; set; } = string.Empty;
    public string? UnfrozenByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public CustomerMembership CustomerMembership { get; set; } = null!;
}
