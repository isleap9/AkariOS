namespace AkariOS.Core.Settings;

/// <summary>
/// Pure lookups that connect catalog roles and numeric defaults to apply requests. Used by the recommended,
/// reset and bulk engines so the affected-id list and the loops always agree.
/// </summary>
public static class RecommendedSettingsResolver
{
    public static string GetPowerCfgDisplayUnits(Setting setting)
        => setting.Numeric?.Units ?? setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault()?.Units ?? string.Empty;

    /// <summary>Index of the first Selection state with an unconditional Recommended role.</summary>
    public static int? GetRecommendedIndex(Setting setting)
    {
        if (setting.Control != ControlKind.Selection)
        {
            return null;
        }

        for (var i = 0; i < setting.States.Count; i++)
        {
            if (setting.States[i].HasRole(RoleKind.Recommended))
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>Build-aware index of the first Selection state that is the Windows default on the live build.</summary>
    public static int? GetDefaultIndex(Setting setting, WinBuild build)
    {
        if (setting.Control != ControlKind.Selection)
        {
            return null;
        }

        for (var i = 0; i < setting.States.Count; i++)
        {
            if (setting.States[i].HasRole(RoleKind.WindowsDefault, build))
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>True when choosing this selection index writes nothing while other states do (a no-op option).</summary>
    public static bool IsNoOpSelection(Setting setting, int index)
        => index >= 0 && index < setting.States.Count
           && setting.States[index].WritesNothing
           && setting.States.Any(state => !state.WritesNothing);

    /// <summary>A setting has a recommended value when a two-state toggle, a numeric, or a selection carries one.</summary>
    public static bool HasRecommendedValue(Setting setting, WinBuild build)
    {
        if (TwoState.GetRecommended(setting, build) is not null)
        {
            return true;
        }

        if (setting.Numeric is { Recommended.Count: > 0 })
        {
            return true;
        }

        return setting.Control == ControlKind.Selection
               && setting.States.Any(state => state.Roles.Any(role => role.Kind == RoleKind.Recommended));
    }

    /// <summary>A setting has a Windows default value when a two-state toggle, a numeric, or a selection carries one.</summary>
    public static bool HasDefaultValue(Setting setting, WinBuild build)
    {
        if (TwoState.GetDefault(setting, build) is not null)
        {
            return true;
        }

        if (setting.Numeric is { WindowsDefault.Count: > 0 })
        {
            return true;
        }

        return setting.Control == ControlKind.Selection
               && setting.States.Any(state => state.HasRole(RoleKind.WindowsDefault, build));
    }

    /// <summary>Apply value for a slider: a powercfg AC/DC dictionary or plain value first, else the simple target value.</summary>
    public static object? BuildNumericApplyValue(Setting setting, bool useRecommended)
        => BuildPowerCfgApplyValue(setting, useRecommended) ?? GetNumericTargetValue(setting, useRecommended);

    public static int? GetNumericTargetValue(Setting setting, bool useRecommended)
    {
        if (setting.Numeric is not { } numeric)
        {
            return null;
        }

        var values = useRecommended ? numeric.Recommended : numeric.WindowsDefault;
        return ContextValueFor(values, PowerContext.Always)
               ?? ContextValueFor(values, PowerContext.AC)
               ?? ContextValueFor(values, PowerContext.DC);
    }

    /// <summary>
    /// Builds the apply value for a powercfg selection or slider: context-scoped roles for a Selection, or
    /// display-unit numeric values for a slider. Separate AC/DC targets get an ACValue/DCValue dictionary.
    /// </summary>
    public static object? BuildPowerCfgApplyValue(Setting setting, bool useRecommended)
    {
        var power = setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault();
        if (power is null)
        {
            return null;
        }

        var separate = power.Mode == PowerModeSupport.Separate;
        var roleKind = useRecommended ? RoleKind.Recommended : RoleKind.WindowsDefault;

        if (setting.Control == ControlKind.Selection)
        {
            var acIndex = IndexOfContextRole(setting, roleKind, PowerContext.AC);
            var dcIndex = IndexOfContextRole(setting, roleKind, PowerContext.DC);
            if (separate)
            {
                if (acIndex is null && dcIndex is null)
                {
                    return null;
                }

                return new Dictionary<string, object?>
                {
                    ["ACValue"] = acIndex ?? 0,
                    ["DCValue"] = dcIndex ?? 0,
                };
            }

            return acIndex ?? dcIndex;
        }

        if (setting.Numeric is { } numeric)
        {
            var contextValues = useRecommended ? numeric.Recommended : numeric.WindowsDefault;
            var acDisplay = ContextValueFor(contextValues, PowerContext.AC);
            var dcDisplay = ContextValueFor(contextValues, PowerContext.DC);
            if (separate)
            {
                if (acDisplay is null && dcDisplay is null)
                {
                    return null;
                }

                return new Dictionary<string, object?>
                {
                    ["ACValue"] = acDisplay ?? 0,
                    ["DCValue"] = dcDisplay ?? 0,
                };
            }

            return acDisplay ?? dcDisplay;
        }

        return null;
    }

    /// <summary>
    /// The recommended AC/DC raw values for a freshly created power plan: a Recommended-role state's powercfg
    /// payload for selections, or display-unit numeric recommended values converted back to system units.
    /// </summary>
    public static (string SubgroupGuid, string SettingGuid, int Ac, int Dc)? ComputePlanRecommendedWrite(Setting setting)
    {
        var power = setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault();
        if (power is null)
        {
            return null;
        }

        var acSystem = RecommendedSystemValue(setting, power, PowerContext.AC);
        var dcSystem = RecommendedSystemValue(setting, power, PowerContext.DC);
        if (acSystem is null && dcSystem is null)
        {
            return null;
        }

        var ac = acSystem ?? dcSystem ?? 0;
        var dc = dcSystem ?? acSystem ?? 0;
        return (power.SubgroupGuid, power.SettingGuid, ac, dc);
    }

    private static int? IndexOfContextRole(Setting setting, RoleKind kind, PowerContext context)
    {
        for (var i = 0; i < setting.States.Count; i++)
        {
            if (setting.States[i].Roles.Any(role => role.Kind == kind && role.Context == context))
            {
                return i;
            }
        }

        return null;
    }

    private static int? ContextValueFor(IReadOnlyList<ContextValue> values, PowerContext context)
    {
        foreach (var value in values)
        {
            if (value.Context == context)
            {
                return value.Value;
            }
        }

        return null;
    }

    private static int? RecommendedSystemValue(Setting setting, PowerCfgTarget power, PowerContext context)
    {
        if (setting.States.Count > 0)
        {
            foreach (var state in setting.States)
            {
                if (state.Roles.Any(role => role.Kind == RoleKind.Recommended && role.Context == context)
                    && state.Set.TryGetValue(power.Key, out var value)
                    && value.WritePayload is not null)
                {
                    return Convert.ToInt32(value.WritePayload, System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            return null;
        }

        if (setting.Numeric is { } numeric)
        {
            var display = ContextValueFor(numeric.Recommended, context);
            return display.HasValue ? PowerCfgValues.ToSystem(display.Value, numeric.Units) : null;
        }

        return null;
    }
}
