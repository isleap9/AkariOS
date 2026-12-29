using System.Globalization;

namespace AkariOS.Core.Settings;

/// <summary>A user or caller request to apply one setting value.</summary>
public sealed record ApplySettingRequest
{
    public required string SettingId { get; init; }

    /// <summary>For Toggle/CheckBox: true selects the on/checked state.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>Selection index, keyed option key, custom-values dictionary, slider value or slideshow folder.</summary>
    public object? Value { get; init; }

    public bool ResetToDefault { get; init; }

    /// <summary>Follow-on applies skip their own relationship resolution (applied as leaves).</summary>
    public bool SkipValuePrerequisites { get; init; }

    /// <summary>For an Action setting: apply the rest of the feature's recommended settings after the action.</summary>
    public bool ApplyRecommended { get; init; }

    /// <summary>Import confirmation: on success apply the feature's recommended settings.</summary>
    public bool CheckboxResult { get; init; }

    /// <summary>Optional pre-read state so the caller can avoid a second detection pass for receipts.</summary>
    public SettingStateResult? BeforeState { get; init; }
}

/// <summary>Resolves every request shape into typed operations. Null means the request shape is not actionable.</summary>
public static class ApplyRequestResolver
{
    public static IReadOnlyList<ApplyOp>? Resolve(
        ApplySettingRequest request,
        IReadOnlyList<Setting> catalog,
        WinBuild? build = null,
        IOptionProviderRegistry? options = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(catalog);

        var setting = catalog.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, request.SettingId, StringComparison.OrdinalIgnoreCase));

        return Resolve(setting, request.Enable, request.Value, request.ResetToDefault, build, options);
    }

    public static IReadOnlyList<ApplyOp>? Resolve(
        Setting? setting,
        bool enable,
        object? value,
        bool resetToDefault,
        WinBuild? build = null,
        IOptionProviderRegistry? options = null)
    {
        if (setting is null)
        {
            return null;
        }

        if (setting.Control == ControlKind.TextBox
            && setting.Targets.OfType<DesktopSlideshowTarget>().FirstOrDefault() is { } slideshow)
        {
            // An empty box leaves the slideshow as it is (a skip, not a failure). So does a network folder:
            // reaching it would send the user's credentials to the share's host.
            return value switch
            {
                string { Length: > 0 } folder when LocalPath.IsLocal(folder) => [new SlideshowSetOp(slideshow, folder)],
                string => [],
                _ => null,
            };
        }

        if (setting.Control == ControlKind.KeyedSelection)
        {
            return value is string key
                   && options?.For(setting.Options!.Source) is { } provider
                   && KeyedOptions.SetFor(setting, key, provider) is { } keyedSet
                ? ApplyPlanBuilder.Build(setting, new SettingState
                {
                    Label = Setting.CustomStateLabel,
                    Set = keyedSet,
                    Effects = provider.EffectFor(setting, key) is { } effect ? [effect] : [],
                }, build)
                : null;
        }

        // Custom detectors only flow through Resolve when they declare per-state effects.
        if (setting.Detector is not null && !setting.States.Any(state => state.Effects.Count > 0))
        {
            return null;
        }

        if (resetToDefault)
        {
            var defaultLabel = (build is { } activeBuild
                ? setting.States.FirstOrDefault(state => state.HasRole(RoleKind.WindowsDefault, activeBuild))
                : setting.States.FirstOrDefault(state => state.HasRole(RoleKind.WindowsDefault)))?.Label;
            if (defaultLabel is not null)
            {
                return ApplyPlanBuilder.Build(setting, defaultLabel, build, reset: true);
            }

            if (setting.Control == ControlKind.Action)
            {
                return null;
            }
        }

        switch (setting.Control)
        {
            case ControlKind.Action:
                return ApplyPlanBuilder.BuildAction(setting);

            case ControlKind.Toggle:
            case ControlKind.CheckBox:
                return BuildForLabel(setting, TwoState.Label(setting.Control, enable), build, resetToDefault);

            case ControlKind.Selection:
                return ResolveSelection(setting, value, build, resetToDefault);

            case ControlKind.Slider:
                return ResolveSlider(setting, value, build);

            default:
                return null;
        }
    }

    private static IReadOnlyList<ApplyOp>? ResolveSelection(Setting setting, object? value, WinBuild? build, bool reset)
    {
        if (value is int index && index >= 0 && index < setting.States.Count)
        {
            return setting.States[index].IsDetectOnly
                ? []
                : BuildForLabel(setting, setting.States[index].Label, build, reset);
        }

        // Asymmetric AC/DC powercfg index pair (tuple from config, record or dictionary from UI).
        if (setting.Targets.Count > 0
            && setting.Targets.All(target => target is PowerCfgTarget { Mode: PowerModeSupport.Separate })
            && TryReadAcDcIndices(value) is { } acDc
            && acDc.Ac >= 0 && acDc.Ac < setting.States.Count
            && acDc.Dc >= 0 && acDc.Dc < setting.States.Count)
        {
            return ApplyPlanBuilder.BuildPowerCfgSelectionAcDc(setting, acDc.Ac, acDc.Dc);
        }

        if (value is IReadOnlyDictionary<string, object?> customValues)
        {
            // Plain registry custom values (targets must carry a value name so AC/DC dictionaries do not match).
            if (setting.Targets.Count > 0
                && setting.Targets.All(target => target is RegTarget
                {
                    PerNetworkInterface: false,
                    PerMonitor: false,
                    CompositeStringKey: null,
                    ListItem: null,
                    ValueName: not null,
                })
                && setting.Targets.OfType<RegTarget>().Any(reg => customValues.ContainsKey(reg.ValueName ?? "KeyExists")))
            {
                return ApplyPlanBuilder.BuildRegistryCustomState(setting, customValues, build);
            }

            if (setting.Targets.OfType<DnsTarget>().Any())
            {
                return ApplyPlanBuilder.BuildDnsCustomState(setting, customValues);
            }

            // Script-only custom state runs only when no registry target exists.
            if (setting.CustomStateScripts.Count > 0 && !setting.Targets.OfType<RegTarget>().Any())
            {
                return ApplyPlanBuilder.BuildCustomStateScripts(setting);
            }
        }

        return null;
    }

    private static IReadOnlyList<ApplyOp>? ResolveSlider(Setting setting, object? value, WinBuild? build)
    {
        if (setting.Numeric is null)
        {
            return null;
        }

        if (!setting.Targets.OfType<PowerCfgTarget>().Any()
            && setting.Targets.OfType<RegTarget>().Any(target => !target.ReadOnly))
        {
            var raw = value switch
            {
                AcDcNumber acDc => acDc.Ac,
                IReadOnlyDictionary<string, object?> dict when dict.TryGetValue("Value", out var number) => TryToInt(number),
                IReadOnlyDictionary<string, object?> dict when dict.TryGetValue("ACValue", out var number) => TryToInt(number),
                _ => TryToInt(value),
            };

            return raw is { } registryValue
                ? ApplyPlanBuilder.BuildRegistryNumeric(
                    setting,
                    Math.Clamp(registryValue, setting.Numeric.Min, setting.Numeric.Max),
                    build)
                : null;
        }

        return value switch
        {
            AcDcNumber acDc => ApplyPlanBuilder.BuildPowerCfgSystemValues(setting,
                [new ContextValue(PowerContext.AC, acDc.Ac), new ContextValue(PowerContext.DC, acDc.Dc)]),
            IReadOnlyDictionary<string, object?> dict
                when dict.TryGetValue("ACValue", out var acRaw) && dict.TryGetValue("DCValue", out var dcRaw)
                     && TryToInt(acRaw) is { } ac && TryToInt(dcRaw) is { } dc
                => ApplyPlanBuilder.BuildPowerCfgNumeric(setting,
                    [new ContextValue(PowerContext.AC, ac), new ContextValue(PowerContext.DC, dc)]),
            _ when TryToInt(value) is { } both
                => ApplyPlanBuilder.BuildPowerCfgSystemValues(setting,
                    [new ContextValue(PowerContext.AC, both), new ContextValue(PowerContext.DC, both)]),
            _ => null,
        };
    }

    /// <summary>Reads an asymmetric AC/DC selection pair from a record, tuple or dictionary.</summary>
    public static (int Ac, int Dc)? TryReadAcDcIndices(object? value)
    {
        switch (value)
        {
            case AcDcNumber pair:
                return (pair.Ac, pair.Dc);
            case ValueTuple<int, int> tuple:
                return (tuple.Item1, tuple.Item2);
            case IReadOnlyDictionary<string, object?> dict
                when dict.TryGetValue("ACValue", out var ac) && dict.TryGetValue("DCValue", out var dc)
                     && TryToInt(ac) is { } acIndex && TryToInt(dc) is { } dcIndex:
                return (acIndex, dcIndex);
            default:
                return null;
        }
    }

    private static IReadOnlyList<ApplyOp>? BuildForLabel(Setting setting, string label, WinBuild? build, bool reset)
    {
        if (!setting.States.Any(state => state.Label == label))
        {
            return null;
        }

        return ApplyPlanBuilder.Build(setting, label, build, reset);
    }

    private static int? TryToInt(object? value)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
