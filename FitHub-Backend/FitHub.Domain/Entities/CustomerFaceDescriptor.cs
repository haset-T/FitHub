namespace FitHub.Domain.Entities;

public class CustomerFaceDescriptor
{
    public int Id { get; set; }
    public int CustomerRecordId { get; set; }
    public string DescriptorJson { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public DateTime RegisteredAtUtc { get; set; }
    public string RegisteredByUserId { get; set; } = string.Empty;
    public DateTime? UpdatedAtUtc { get; set; }

    public CustomerRecord CustomerRecord { get; set; } = null!;
}
