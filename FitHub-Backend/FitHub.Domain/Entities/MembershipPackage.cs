namespace FitHub.Domain.Entities;

public class MembershipPackage
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int DurationInMonths { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
    public int FreezeDaysAllowed { get; set; } = 0;
}