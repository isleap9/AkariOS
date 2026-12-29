using System.Text.Json;
using System.Text.Json.Serialization;
using AkariOS.Core.Settings;

namespace AkariOS.Core.Profiles;

/// <summary>One setting target inside a profile document.</summary>
public sealed record ProfileEntry
{
    public required string SettingId { get; init; }

    /// <summary>"recommended", "default", or an explicit catalog state label / keyed option key.</summary>
    public string Target { get; init; } = "recommended";
}

/// <summary>Portable, data-only profile. It can reference catalog IDs and target states, never code.</summary>
public sealed record ProfileDocument
{
    public int SchemaVersion { get; init; } = ProfileSchema.CurrentVersion;

    public required string Name { get; init; }

    public string Description { get; init; } = string.Empty;

    public string Author { get; init; } = string.Empty;

    public IReadOnlyList<ProfileEntry> Entries { get; init; } = [];
}

public sealed record ProfileValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static ProfileValidationResult Ok { get; } = new(true, []);
}

/// <summary>JSON persistence for profiles; malformed input is reported as a clear validation error.</summary>
public static class ProfileSchema
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string Serialize(ProfileDocument profile)
        => JsonSerializer.Serialize(profile, Options);

    public static bool TryDeserialize(string json, out ProfileDocument? profile, out string error)
    {
        profile = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "The profile file is empty.";
            return false;
        }

        try
        {
            profile = JsonSerializer.Deserialize<ProfileDocument>(json, Options);
            if (profile is null)
            {
                error = "The profile file does not contain a profile.";
                return false;
            }

            return true;
        }
        catch (JsonException ex)
        {
            error = "The profile file is not valid JSON: " + ex.Message;
            return false;
        }
    }
}

public sealed record ResolvedProfileEntry(Setting Setting, ApplySettingRequest? Request, string Target, string DisplayTarget, string? SkipReason);

public static class ProfileValidator
{
    public static ProfileValidationResult Validate(ProfileDocument profile, IReadOnlyDictionary<string, Setting> catalog)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(catalog);

        var errors = new List<string>();
        if (profile.SchemaVersion != ProfileSchema.CurrentVersion)
        {
            errors.Add($"Unsupported profile schema version {profile.SchemaVersion}. Expected {ProfileSchema.CurrentVersion}.");
        }

        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            errors.Add("The profile name is required.");
        }

        if (profile.Entries.Count == 0)
        {
            errors.Add("The profile contains no settings.");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in profile.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.SettingId))
            {
                errors.Add("A profile entry has no setting id.");
                continue;
            }

            if (!seen.Add(entry.SettingId))
            {
                errors.Add($"Duplicate setting id '{entry.SettingId}'.");
                continue;
            }

            if (!catalog.TryGetValue(entry.SettingId, out var setting))
            {
                errors.Add($"Unknown setting id '{entry.SettingId}'.");
                continue;
            }

            if (!IsValidTarget(setting, entry.Target))
            {
                errors.Add($"Unknown target '{entry.Target}' for setting '{entry.SettingId}'.");
            }
        }

        return errors.Count == 0 ? ProfileValidationResult.Ok : new ProfileValidationResult(false, errors);
    }

    public static bool IsValidTarget(Setting setting, string target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        if (string.Equals(target, "recommended", StringComparison.OrdinalIgnoreCase)
            || string.Equals(target, "default", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return setting.Control switch
        {
            ControlKind.Toggle or ControlKind.CheckBox => string.Equals(target, TwoState.OnLabel(setting.Control), StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, TwoState.OffLabel(setting.Control), StringComparison.OrdinalIgnoreCase),
            ControlKind.Selection => setting.States.Any(state => string.Equals(state.Label, target, StringComparison.OrdinalIgnoreCase)),
            ControlKind.KeyedSelection => true,
            _ => false,
        };
    }
}

public static class ProfileRequestResolver
{
    public static ResolvedProfileEntry Resolve(Setting setting, string target, WinBuild build)
    {
        ArgumentNullException.ThrowIfNull(setting);
        var normalized = (target ?? string.Empty).Trim();
        if (string.Equals(normalized, "recommended", StringComparison.OrdinalIgnoreCase))
        {
            var request = BuildNamed(setting, useRecommended: true, build);
            return request is null
                ? new ResolvedProfileEntry(setting, null, normalized, "Recommended", "No recommended value.")
                : new ResolvedProfileEntry(setting, request, normalized, DescribeRecommended(setting, request), null);
        }

        if (string.Equals(normalized, "default", StringComparison.OrdinalIgnoreCase))
        {
            var request = BuildNamed(setting, useRecommended: false, build);
            return request is null
                ? new ResolvedProfileEntry(setting, null, normalized, "Windows default", "No Windows default.")
                : new ResolvedProfileEntry(setting, request, normalized, DescribeLabel(setting, "Windows default"), null);
        }

        switch (setting.Control)
        {
            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                var on = string.Equals(normalized, TwoState.OnLabel(setting.Control), StringComparison.OrdinalIgnoreCase);
                var off = string.Equals(normalized, TwoState.OffLabel(setting.Control), StringComparison.OrdinalIgnoreCase);
                if (!on && !off)
                {
                    return Skip(setting, normalized, "Unsupported toggle target.");
                }

                return new ResolvedProfileEntry(setting, new ApplySettingRequest { SettingId = setting.Id, Enable = on }, normalized, on ? "On" : "Off", null);

            case ControlKind.Selection:
                var index = -1;
                for (var i = 0; i < setting.States.Count; i++)
                {
                    if (string.Equals(setting.States[i].Label, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    return Skip(setting, normalized, "This state is not available on this PC.");
                }

                return new ResolvedProfileEntry(setting,
                    new ApplySettingRequest { SettingId = setting.Id, Enable = true, Value = index },
                    normalized,
                    setting.States[index].DisplayCaption,
                    null);

            case ControlKind.KeyedSelection:
                return new ResolvedProfileEntry(setting,
                    new ApplySettingRequest { SettingId = setting.Id, Enable = true, Value = normalized },
                    normalized,
                    normalized,
                    null);

            default:
                return Skip(setting, normalized, "This setting type cannot be applied from a profile.");
        }
    }

    private static ResolvedProfileEntry Skip(Setting setting, string target, string reason)
        => new(setting, null, target, target, reason);

    private static ApplySettingRequest? BuildNamed(Setting setting, bool useRecommended, WinBuild build)
    {
        switch (setting.Control)
        {
            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                var value = useRecommended ? TwoState.GetRecommended(setting, build) : TwoState.GetDefault(setting, build);
                if (value is not bool on)
                {
                    return null;
                }

                return new ApplySettingRequest { SettingId = setting.Id, Enable = on, ResetToDefault = !useRecommended };

            case ControlKind.Selection:
                object? selected = RecommendedSettingsResolver.BuildPowerCfgApplyValue(setting, useRecommended);
                selected ??= useRecommended
                    ? RecommendedSettingsResolver.GetRecommendedIndex(setting)
                    : RecommendedSettingsResolver.GetDefaultIndex(setting, build);
                return selected is null
                    ? null
                    : new ApplySettingRequest { SettingId = setting.Id, Enable = true, Value = selected, ResetToDefault = !useRecommended };

            case ControlKind.Slider:
                var numeric = RecommendedSettingsResolver.BuildNumericApplyValue(setting, useRecommended);
                return numeric is null
                    ? null
                    : new ApplySettingRequest { SettingId = setting.Id, Enable = true, Value = numeric, ResetToDefault = !useRecommended };

            default:
                return null;
        }
    }

    private static string DescribeRecommended(Setting setting, ApplySettingRequest request)
    {
        if (setting.Control is ControlKind.Toggle or ControlKind.CheckBox)
        {
            return request.Enable ? "On" : "Off";
        }

        if (setting.Control == ControlKind.Selection && request.Value is int index && index >= 0 && index < setting.States.Count)
        {
            return setting.States[index].DisplayCaption;
        }

        if (setting.Control == ControlKind.Selection && RecommendedSettingsResolver.GetRecommendedIndex(setting) is int recIndex)
        {
            return setting.States[recIndex].DisplayCaption;
        }

        return "Recommended";
    }

    private static string DescribeLabel(Setting setting, string fallback)
        => setting.Control == ControlKind.Selection && RecommendedSettingsResolver.GetDefaultIndex(setting, default) is int index
            ? setting.States[index].DisplayCaption
            : fallback;
}

public static class ProfileBuilder
{
    /// <summary>Snapshots the current state of eligible settings into a portable profile document.</summary>
    public static ProfileDocument FromStates(
        string name,
        string description,
        IReadOnlyList<Setting> settings,
        IReadOnlyDictionary<string, SettingStateResult> states)
    {
        var entries = new List<ProfileEntry>();
        foreach (var setting in settings)
        {
            if (setting.IsPreference || setting.Control is ControlKind.Action or ControlKind.KeyedSelection or ControlKind.Slider or ControlKind.TextBox or ControlKind.List)
            {
                continue;
            }

            if (!states.TryGetValue(setting.Id, out var state) || !state.Success)
            {
                continue;
            }

            string? target = setting.Control switch
            {
                ControlKind.Toggle or ControlKind.CheckBox => state.StateLabel,
                ControlKind.Selection => state.StateLabel,
                _ => null,
            };

            if (string.IsNullOrWhiteSpace(target) || !ProfileValidator.IsValidTarget(setting, target))
            {
                continue;
            }

            entries.Add(new ProfileEntry { SettingId = setting.Id, Target = target });
        }

        return new ProfileDocument
        {
            SchemaVersion = ProfileSchema.CurrentVersion,
            Name = name,
            Description = description,
            Entries = entries,
        };
    }
}
