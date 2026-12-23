namespace FitHub.Domain.Entities;

public class TrainerAssignment
{
    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public int TrainerProfileId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? PeriodEndDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string AssignedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string? Note { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public TrainerProfile TrainerProfile { get; set; } = null!;
}
