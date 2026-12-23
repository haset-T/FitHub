namespace FitHub.Api.Identity;

public sealed record FaceDescriptorItemDto(
    int CustomerRecordId,
    string FullName,
    string Phone,
    float[] Descriptor,
    string ModelVersion,
    DateTime RegisteredAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record SaveFaceDescriptorRequest(
    float[] Descriptor,
    string? ModelVersion = null);

public sealed record SaveFaceDescriptorResponseDto(
    int CustomerRecordId,
    string ModelVersion,
    DateTime RegisteredAtUtc,
    DateTime? UpdatedAtUtc,
    bool IsUpdate);

public sealed record CustomerFaceStatusDto(
    bool HasFaceRegistered,
    bool HasActiveMembership);
