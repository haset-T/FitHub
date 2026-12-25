namespace FitHub.Domain.Entities;

public class CustomerRecord
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public string? Email { get; set; }
    public string? UserId { get; set; }
    public string? PhotoUrl { get; set; }
}
