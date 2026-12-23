namespace FitHub.Domain.Entities;

public class TrainerFollowUp
{
    public int Id { get; set; }
    public int TrainerProfileId { get; set; }
    public int CustomerRecordId { get; set; }
    public string Note { get; set; } = string.Empty;
    public DateTime FollowedUpAtUtc { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;

    public TrainerProfile TrainerProfile { get; set; } = null!;
    public CustomerRecord CustomerRecord { get; set; } = null!;
}
