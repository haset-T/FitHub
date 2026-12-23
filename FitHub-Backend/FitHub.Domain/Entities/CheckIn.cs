namespace FitHub.Domain.Entities;

public enum CheckInSourceType
{
    Membership = 0,
    DailyPass = 1
}

public enum CheckInMethod
{
    Manual = 0,
    FaceId = 1
}

public class CheckIn
{
    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public DateOnly CheckInDate { get; set; }
    public DateTime CheckedInAtUtc { get; set; }
    public CheckInSourceType SourceType { get; set; }
    public int? CustomerMembershipId { get; set; }
    public int? DailyPassId { get; set; }
    public CheckInMethod Method { get; set; } = CheckInMethod.Manual;
    public int? TrainerProfileId { get; set; }
    public bool IsTrainingSession { get; set; }
    public string CheckedInByUserId { get; set; } = string.Empty;
    public DateTime? UndoneAtUtc { get; set; }
    public string? UndoneByUserId { get; set; }
    public string? UndoReason { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public CustomerMembership? CustomerMembership { get; set; }
    public DailyPass? DailyPass { get; set; }
    public TrainerProfile? TrainerProfile { get; set; }
}
