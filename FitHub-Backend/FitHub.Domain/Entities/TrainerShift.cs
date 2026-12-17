namespace FitHub.Domain.Entities;

public class TrainerShift
{
    public int Id { get; set; }
    public int TrainerProfileId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public TrainerProfile TrainerProfile { get; set; } = null!;
}
