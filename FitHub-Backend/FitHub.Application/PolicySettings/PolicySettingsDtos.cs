namespace FitHub.Application.PolicySettings;

public sealed record PolicySettingItemDto(
    string Key,
    string Value,
    bool IsActive);

public sealed record PolicySettingGroupMetaDto(
    string GroupKey,
    string? LastChangedBy,
    string? LastChangedAtEthiopia);

public sealed record PolicySettingsResponseDto(
    IReadOnlyList<PolicySettingItemDto> Settings,
    IReadOnlyList<PolicySettingGroupMetaDto> Groups);

public sealed record UpdatePolicySettingsRequest(
    IReadOnlyDictionary<string, string>? Settings);

public sealed record UpdatePolicySettingsResult(
    bool Succeeded,
    PolicySettingsResponseDto? Response = null,
    string? ErrorMessage = null,
    IReadOnlyDictionary<string, string>? FieldErrors = null);
