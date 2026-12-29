namespace AkariOS.Core.Settings;

/// <summary>
/// Maps batch detection results into the UI-facing state model: current selection index, switch position,
/// slider value, keyed selection, text value, and why a value is Custom/Malformed/Undetermined.
/// </summary>
public sealed class CatalogSettingStateProvider : ICatalogSettingStateProvider
{
    public const int CustomStateIndex = -1;

    private readonly ICatalogDetectionService _detection;
    private readonly Func<WinBuild> _currentBuild;

    public CatalogSettingStateProvider(ICatalogDetectionService detection, Func<WinBuild> currentBuild)
    {
        _detection = detection ?? throw new ArgumentNullException(nameof(detection));
        _currentBuild = currentBuild ?? throw new ArgumentNullException(nameof(currentBuild));
    }

    public async Task<Dictionary<string, SettingStateResult>> GetStatesAsync(
        IReadOnlyList<Setting> settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var detectionInput = settings
            .GroupBy(setting => setting.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();

        var detected = await _detection.DetectAsync(detectionInput, cancellationToken).ConfigureAwait(false);
        var build = _currentBuild();

        var results = new Dictionary<string, SettingStateResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in settings)
        {
            var result = detected.TryGetValue(setting.Id, out var raw) ? raw : null;
            results[setting.Id] = Map(setting, result, build);
        }

        return results;
    }

    private static SettingStateResult Map(Setting setting, CatalogDetectionResult? raw, WinBuild build)
    {
        if (raw is null)
        {
            return new SettingStateResult { Success = false, ErrorMessage = "no detection result" };
        }

        // A legitimate Custom state has Detected=false but still reports Success=true.
        var result = new SettingStateResult
        {
            Success = true,
            StateLabel = raw.StateLabel,
            IsEnabled = DeriveIsEnabled(setting, raw, build),
            AcValue = raw.AcValue,
            DcValue = raw.DcValue,
            Readings = raw.Readings,
            CatchAll = raw.CatchAll,
            Outcome = raw.Outcome,
            OutcomeDetail = raw.OutcomeDetail,
        };

        if (setting.Options is not null)
        {
            return result with
            {
                CurrentValue = 0,
                DynamicOptions = raw.Options,
                DynamicSelection = raw.StateLabel,
            };
        }

        switch (setting.Control)
        {
            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                return result with { Outcome = raw.Outcome, OutcomeDetail = raw.OutcomeDetail };

            case ControlKind.Selection:
                if (raw.Outcome is SettingDetectionOutcome.Malformed or SettingDetectionOutcome.Undetermined)
                {
                    return result with
                    {
                        CurrentValue = CustomStateIndex,
                        Outcome = raw.Outcome,
                        OutcomeDetail = raw.OutcomeDetail,
                    };
                }

                var labelIndex = ResolveSelectionIndex(setting, raw.StateLabel);
                if (labelIndex != CustomStateIndex)
                {
                    return result with { CurrentValue = labelIndex, Outcome = SettingDetectionOutcome.Resolved };
                }

                var valueMatchIndex = ResolveSelectionByReadings(setting, raw, build);
                return result with
                {
                    CurrentValue = valueMatchIndex,
                    Outcome = valueMatchIndex == CustomStateIndex ? SettingDetectionOutcome.Custom : SettingDetectionOutcome.Resolved,
                };

            case ControlKind.Slider:
                return result with { CurrentValue = raw.Value };

            case ControlKind.TextBox:
                return result with { CurrentValue = SeededText(setting, raw.Readings) };

            default:
                return result;
        }
    }

    /// <summary>
    /// "Enabled" anchor for non-two-state controls: true when the reading is not the Windows default state on
    /// the live build (or is a Custom/unrecognized value); false when no anchor exists.
    /// </summary>
    public static bool DeriveIsEnabled(Setting setting, CatalogDetectionResult raw, WinBuild build)
    {
        if (setting.Numeric is { } numeric)
        {
            if (raw.Value is not int rawAc)
            {
                return false;
            }

            var defaultValue = numeric.WindowsDefault.FirstOrDefault(value => value.Context == PowerContext.AC)
                               ?? numeric.WindowsDefault.FirstOrDefault(value => value.Context == PowerContext.Always);
            if (defaultValue is null)
            {
                return false;
            }

            return PowerCfgValues.ToDisplay(rawAc, numeric.Units) != defaultValue.Value;
        }

        if (TwoState.Is(setting.Control))
        {
            return string.Equals(raw.StateLabel, TwoState.OnLabel(setting.Control), StringComparison.OrdinalIgnoreCase);
        }

        if (setting.Options is not null || setting.Control == ControlKind.Action)
        {
            return false;
        }

        bool IsWindowsDefaultState(SettingState state)
            => state.HasRole(RoleKind.WindowsDefault, build, PowerContext.Always)
               || state.HasRole(RoleKind.WindowsDefault, build, PowerContext.AC);

        if (!setting.States.Any(IsWindowsDefaultState))
        {
            return false;
        }

        var resolved = setting.StateOf(raw.StateLabel);
        return resolved is null || !IsWindowsDefaultState(resolved);
    }

    private static int ResolveSelectionIndex(Setting setting, string? label)
    {
        if (label is not null)
        {
            var states = setting.States;
            for (var i = 0; i < states.Count; i++)
            {
                if (string.Equals(states[i].Label, label, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }

        return CustomStateIndex;
    }

    /// <summary>
    /// Value-match fallback: when no state label came back, re-match the raw registry readings against the
    /// setting's states. Malformed and Undetermined outcomes never reach here.
    /// </summary>
    private static int ResolveSelectionByReadings(Setting setting, CatalogDetectionResult raw, WinBuild build)
    {
        if (raw.Readings is null)
        {
            return CustomStateIndex;
        }

        var readings = new DictReadings();
        var activeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in setting.Targets.OfType<RegTarget>())
        {
            if (!target.IsActiveOn(build))
            {
                continue;
            }

            var readingKey = target.ValueName ?? "KeyExists";
            if (!raw.Readings.TryGetValue(readingKey, out var value))
            {
                continue;
            }

            activeKeys.Add(target.Key);
            readings.Set(target.Key, value, value is not null || target.ValueName is null);
        }

        if (activeKeys.Count == 0)
        {
            return CustomStateIndex;
        }

        var label = StateDetectionEngine.Detect(setting.States, readings, activeKeys);
        return ResolveSelectionIndex(setting, label);
    }

    private static string? SeededText(Setting setting, IReadOnlyDictionary<string, object?>? readings)
    {
        if (setting.TextBox?.SeedKey is { } key && SeedReading(setting, key, readings) is { Length: > 0 } read)
        {
            return read;
        }

        return setting.TextBox?.Default;
    }

    // Readings are filed by registry value name; a target without a value name is filed by its own key.
    private static string? SeedReading(Setting setting, string targetKey, IReadOnlyDictionary<string, object?>? readings)
    {
        if (readings is null)
        {
            return null;
        }

        var readingKey = setting.Targets.OfType<RegTarget>().FirstOrDefault(target => target.Key == targetKey) is { } reg
            ? reg.ValueName ?? "KeyExists"
            : targetKey;
        return readings.TryGetValue(readingKey, out var value) ? value as string : null;
    }
}
