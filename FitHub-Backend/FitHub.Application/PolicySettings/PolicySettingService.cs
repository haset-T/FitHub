using System.Globalization;
using FitHub.Application.Admin;
using FitHub.Domain.Entities;

namespace FitHub.Application.PolicySettings;

public sealed class PolicySettingService(
    IPolicySettingRepository repository,
    IAuditLogger auditLogger)
{
    public async Task<PolicySettingsResponseDto> GetAllAsync(CancellationToken cancellationToken)
    {
        var stored = await repository.GetAllAsync(cancellationToken);
        return BuildResponse(stored);
    }

    public async Task<UpdatePolicySettingsResult> UpdateAsync(
        UpdatePolicySettingsRequest request,
        AuditActor actor,
        CancellationToken cancellationToken)
    {
        if (request.Settings is null || request.Settings.Count == 0)
        {
            return new(false, ErrorMessage: "No settings were provided.");
        }

        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        var normalized = new Dictionary<string, string>(StringComparer.Ordinal);

        // 1. Whitelist check & per-field validation
        foreach (var (rawKey, rawValue) in request.Settings)
        {
            var key = rawKey?.Trim() ?? string.Empty;
            if (!PolicySettingDefaults.ByKey.TryGetValue(key, out var def))
            {
                return new(false, ErrorMessage: $"Unknown setting key '{key}'.");
            }

            var value = (rawValue ?? string.Empty).Trim();
            var error = ValidateValue(def, value);
            if (error is not null)
            {
                fieldErrors[key] = error;
            }
            else
            {
                normalized[key] = NormalizeValue(def, value);
            }
        }

        if (normalized.ContainsKey(PolicySettingDefaults.FreezeExtendEndDate))
        {
            normalized[PolicySettingDefaults.FreezeExtendEndDate] = "true";
        }

        if (fieldErrors.Count > 0)
        {
            return new(false, ErrorMessage: "Please fix the highlighted errors.", FieldErrors: fieldErrors);
        }

        // Load existing settings for cross-field validation and change detection
        var allStored = await repository.GetAllAsync(cancellationToken);
        var effectiveValues = BuildEffectiveValues(allStored);
        foreach (var (k, v) in normalized)
        {
            effectiveValues[k] = v;
        }

        // 2. Cross-field validation: at least one payment method must stay enabled
        var touchesPayments = normalized.Keys.Any(k =>
            k is PolicySettingDefaults.PaymentCashEnabled
              or PolicySettingDefaults.PaymentBankTransferEnabled
              or PolicySettingDefaults.PaymentChapaEnabled);

        if (touchesPayments)
        {
            var cashOn = ParseBoolOrDefault(effectiveValues[PolicySettingDefaults.PaymentCashEnabled], true);
            var bankOn = ParseBoolOrDefault(effectiveValues[PolicySettingDefaults.PaymentBankTransferEnabled], true);
            var chapaOn = ParseBoolOrDefault(effectiveValues[PolicySettingDefaults.PaymentChapaEnabled], true);
            if (!cashOn && !bankOn && !chapaOn)
            {
                fieldErrors[PolicySettingDefaults.PaymentCashEnabled] =
                    "At least one payment method must stay enabled.";
            }
        }

        // 3. Cross-field validation: freeze tiers and min_days
        var touchesFreezeRange = normalized.Keys.Any(k =>
            k is PolicySettingDefaults.FreezeMinDays
              or PolicySettingDefaults.FreezeDays1Month
              or PolicySettingDefaults.FreezeDays3MonthsPlus);

        if (touchesFreezeRange)
        {
            var minDays = ParseIntOrDefault(effectiveValues[PolicySettingDefaults.FreezeMinDays], 3);
            var tier1Days = ParseIntOrDefault(effectiveValues[PolicySettingDefaults.FreezeDays1Month], 7);
            var tier3Days = ParseIntOrDefault(effectiveValues[PolicySettingDefaults.FreezeDays3MonthsPlus], 30);

            if (minDays < 3)
            {
                fieldErrors[PolicySettingDefaults.FreezeMinDays] =
                    "Minimum freeze length must be at least 3 days.";
            }

            if (tier3Days < tier1Days)
            {
                fieldErrors[PolicySettingDefaults.FreezeDays3MonthsPlus] =
                    "Memberships of 3 months or longer must allow at least as many freeze days as memberships of 1 or 2 months.";
            }

            if (tier1Days > 0 && minDays > tier1Days)
            {
                fieldErrors[PolicySettingDefaults.FreezeMinDays] =
                    "Minimum freeze length cannot be greater than the allowance for memberships of 1 or 2 months.";
            }
            else if (tier3Days > 0 && minDays > tier3Days)
            {
                fieldErrors[PolicySettingDefaults.FreezeMinDays] =
                    "Minimum freeze length cannot be greater than the allowance for memberships of 3 months or longer.";
            }
        }

        if (normalized.ContainsKey(PolicySettingDefaults.FreezeExtendEndDate))
        {
            normalized[PolicySettingDefaults.FreezeExtendEndDate] = "true";
        }

        if (fieldErrors.Count > 0)
        {
            return new(false, ErrorMessage: "Please fix the highlighted errors.", FieldErrors: fieldErrors);
        }

        // 4. Persist all changes + audit rows in ONE SaveChangesAsync
        var tracked = await repository.GetByKeysForUpdateAsync(normalized.Keys.ToArray(), cancellationToken);
        var trackedMap = tracked.ToDictionary(s => s.Key, StringComparer.Ordinal);
        var nowUtc = DateTime.UtcNow;
        var changedCount = 0;

        foreach (var (key, newValue) in normalized)
        {
            var def = PolicySettingDefaults.ByKey[key];
            if (trackedMap.TryGetValue(key, out var existing))
            {
                var oldValue = SanitizeStoredValue(def, existing.Value);
                if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
                {
                    continue;
                }

                existing.Value = newValue;
                existing.UpdatedByUserId = actor.UserId;
                existing.UpdatedByName = actor.Name;
                existing.UpdatedAtUtc = nowUtc;
                auditLogger.Add(
                    actor,
                    action: "UpdateSetting",
                    targetType: "Setting",
                    targetId: key,
                    targetLabel: def.Label,
                    targetRole: "",
                    details: $"{FormatForAudit(oldValue)} to {FormatForAudit(newValue)}");
                changedCount++;
            }
            else
            {
                var oldValue = def.DefaultValue;
                repository.Add(new PolicySetting
                {
                    Key = key,
                    Value = newValue,
                    UpdatedByUserId = actor.UserId,
                    UpdatedByName = actor.Name,
                    UpdatedAtUtc = nowUtc
                });

                if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
                {
                    auditLogger.Add(
                        actor,
                        action: "UpdateSetting",
                        targetType: "Setting",
                        targetId: key,
                        targetLabel: def.Label,
                        targetRole: "",
                        details: $"{FormatForAudit(oldValue)} to {FormatForAudit(newValue)}");
                }

                changedCount++;
            }
        }

        if (changedCount > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var updated = await repository.GetAllAsync(cancellationToken);
        return new(true, Response: BuildResponse(updated));
    }

    private static PolicySettingsResponseDto BuildResponse(IReadOnlyList<PolicySetting> stored)
    {
        var storedMap = stored.ToDictionary(s => s.Key, StringComparer.Ordinal);
        var items = new List<PolicySettingItemDto>(PolicySettingDefaults.All.Count);

        foreach (var def in PolicySettingDefaults.All)
        {
            var value = storedMap.TryGetValue(def.Key, out var row)
                ? SanitizeStoredValue(def, row.Value)
                : def.DefaultValue;

            items.Add(new PolicySettingItemDto(def.Key, value, def.IsActive));
        }

        var groups = PolicySettingDefaults.All
            .GroupBy(d => d.GroupKey, StringComparer.Ordinal)
            .Select(g =>
            {
                var latest = stored
                    .Where(s => g.Any(d => d.Key == s.Key))
                    .OrderByDescending(s => s.UpdatedAtUtc)
                    .ThenBy(s => s.Key, StringComparer.Ordinal)
                    .FirstOrDefault();

                if (latest is null)
                {
                    return new PolicySettingGroupMetaDto(g.Key, null, null);
                }

                var ethiopiaText = latest.UpdatedAtUtc
                    .AddHours(3)
                    .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

                return new PolicySettingGroupMetaDto(
                    g.Key,
                    string.IsNullOrWhiteSpace(latest.UpdatedByName) ? "Admin" : latest.UpdatedByName,
                    ethiopiaText);
            })
            .ToList();

        return new PolicySettingsResponseDto(items, groups);
    }

    private static Dictionary<string, string> BuildEffectiveValues(IReadOnlyList<PolicySetting> stored)
    {
        var storedMap = stored.ToDictionary(s => s.Key, StringComparer.Ordinal);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var def in PolicySettingDefaults.All)
        {
            result[def.Key] = storedMap.TryGetValue(def.Key, out var row)
                ? SanitizeStoredValue(def, row.Value)
                : def.DefaultValue;
        }
        return result;
    }

    private static string? ValidateValue(PolicySettingDefinition def, string value)
    {
        switch (def.DataType)
        {
            case "string":
                if (def.MaxLength.HasValue && value.Length > def.MaxLength.Value)
                {
                    return $"{def.Label} must be at most {def.MaxLength.Value} characters.";
                }
                return null;

            case "int":
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal))
                {
                    return "Enter a whole number.";
                }
                if (def.MinInt.HasValue && intVal < def.MinInt.Value)
                {
                    return $"Must be at least {def.MinInt.Value}.";
                }
                if (def.MaxInt.HasValue && intVal > def.MaxInt.Value)
                {
                    return $"Must be at most {def.MaxInt.Value}.";
                }
                return null;

            case "bool":
                if (!bool.TryParse(value, out _))
                {
                    return "Must be true or false.";
                }
                return null;

            case "enum":
                if (def.AllowedValues is not null &&
                    !def.AllowedValues.Contains(value, StringComparer.OrdinalIgnoreCase))
                {
                    return "Select a valid option.";
                }
                return null;

            case "roles":
                if (string.IsNullOrWhiteSpace(value))
                {
                    return null;
                }
                if (string.Equals(value, "admin_and_receptionist", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                var allowed = def.AllowedValues ?? [];
                foreach (var rawPart in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (!allowed.Contains(rawPart, StringComparer.OrdinalIgnoreCase))
                    {
                        return $"Unknown role '{rawPart}'. Allowed roles are: admin, receptionist, customer.";
                    }
                }
                return null;

            default:
                return "Invalid setting type.";
        }
    }

    private static string NormalizeValue(PolicySettingDefinition def, string value) =>
        def.DataType switch
        {
            "bool" => bool.Parse(value) ? "true" : "false",
            "int" => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture),
            "enum" => value.ToLowerInvariant(),
            "roles" => NormalizeRoles(def, value),
            _ => value
        };

    private static string NormalizeRoles(PolicySettingDefinition def, string value)
    {
        if (string.Equals(value, "admin_and_receptionist", StringComparison.OrdinalIgnoreCase))
        {
            return "admin,receptionist";
        }

        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "admin" };
        if (!string.IsNullOrWhiteSpace(value))
        {
            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                selected.Add(part.ToLowerInvariant());
            }
        }

        var order = def.AllowedValues ?? ["admin", "receptionist", "customer"];
        return string.Join(',', order.Where(r => selected.Contains(r)));
    }

    private static string SanitizeStoredValue(PolicySettingDefinition def, string? storedValue)
    {
        if (storedValue is null)
        {
            return def.DefaultValue;
        }

        var trimmed = storedValue.Trim();
        return ValidateValue(def, trimmed) is null
            ? NormalizeValue(def, trimmed)
            : def.DefaultValue;
    }

    private static bool ParseBoolOrDefault(string value, bool fallback) =>
        bool.TryParse(value, out var b) ? b : fallback;

    private static int ParseIntOrDefault(string value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : fallback;

    private static string FormatForAudit(string value) =>
        string.IsNullOrEmpty(value) ? "(empty)" : value;
}
