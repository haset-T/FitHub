namespace FitHub.Domain.Entities;

public enum DailyPassStatus
{
    Active = 0,
    Scheduled = 1,
    Expired = 2
}

public class DailyPass
{
    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public int PaymentId { get; set; }
    public DateOnly PassDate { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
    public Payment Payment { get; set; } = null!;

    public DailyPassStatus GetStatus(DateOnly todayEthiopia) =>
        PassDate == todayEthiopia
            ? DailyPassStatus.Active
            : PassDate > todayEthiopia
                ? DailyPassStatus.Scheduled
                : DailyPassStatus.Expired;
}
