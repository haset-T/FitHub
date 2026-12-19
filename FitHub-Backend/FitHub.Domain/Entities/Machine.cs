namespace FitHub.Domain.Entities;

public enum MuscleGroup
{
    Chest = 0,
    Back = 1,
    Legs = 2,
    Shoulders = 3,
    Arms = 4,
    Core = 5,
    Cardio = 6,
    FullBody = 7
}

public class Machine
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string NormalizedName { get; set; } = null!;
    public MuscleGroup MuscleGroup { get; set; }
    public string ShortDescription { get; set; } = null!;
    public string HowToUseSteps { get; set; } = null!;
    public string? YouTubeUrl { get; set; }
    public string? VideoFileName { get; set; }
    public string? VideoContentType { get; set; }
    public long? VideoSizeBytes { get; set; }
    public string? ImageFileName { get; set; }
    public string? ImageContentType { get; set; }
    public long? ImageSizeBytes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
