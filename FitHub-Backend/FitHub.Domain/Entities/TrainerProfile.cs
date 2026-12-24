namespace FitHub.Domain.Entities;

public enum Gender
{
    Male = 1,
    Female = 2
}

public class TrainerProfile
{
    public const int MaxClientsPerTrainer = 15;
    public const int BusyClientWarningThreshold = 8;
    public const int MaxStartDaysAhead = 3;

    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Gender Gender { get; set; }
    public int YearsOfExperience { get; set; }
    public string Certification { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public List<TrainerShift> Shifts { get; set; } = [];
}
