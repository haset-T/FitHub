namespace FitHub.Domain.Entities;

public class TrainerNotification
{
    public const string TypeClientAssigned = "ClientAssigned";
    public const string TypeClientRemoved = "ClientRemoved";
    public const string TypeClientChanged = "ClientChanged";
    public const string TypeClientFrozen = "ClientFrozen";
    public const string TypeClientUnfrozen = "ClientUnfrozen";
    public const string TypePeriodEndingSoon = "PeriodEndingSoon";
    public const string TypePhotoApproved = "PhotoApproved";
    public const string TypePhotoRejected = "PhotoRejected";

    public int Id { get; set; }
    public int TrainerProfileId { get; set; }
    public int? CustomerRecordId { get; set; }
    public int? TrainerAssignmentId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }

    public TrainerProfile TrainerProfile { get; set; } = null!;
    public CustomerRecord? CustomerRecord { get; set; }
    public TrainerAssignment? TrainerAssignment { get; set; }
}
