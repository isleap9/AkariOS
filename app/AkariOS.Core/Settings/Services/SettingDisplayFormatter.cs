using System.Globalization;

namespace AkariOS.Core.Settings;

/// <summary>
/// Human-readable "before → after" labels for change receipts. Powercfg values render as AC/DC pairs, with the
/// DC half only on battery-equipped machines (the applier never writes DC there, so displaying it would lie).
/// </summary>
public static class SettingDisplayFormatter
{
    public static string FormatState(
        Setting setting,
        bool enable,
        object? value,
        bool hasBattery,
        IReadOnlyList<DynamicOption>? options = null)
    {
        ArgumentNullException.ThrowIfNull(setting);

        switch (setting.Control)
        {
            case ControlKind.KeyedSelection:
                return value is string key
                    ? options?.FirstOrDefault(option => string.Equals(option.Value, key, StringComparison.OrdinalIgnoreCase))?.Label ?? key
                    : "Custom";

            case ControlKind.Selection:
                if (value is int index)
                {
                    return OptionLabel(setting, index);
                }

                if (value is AcDcNumber pair)
                {
                    return ComposeAcDc(OptionLabel(setting, pair.Ac), OptionLabel(setting, pair.Dc), hasBattery);
                }

                if (value is ValueTuple<int, int> tuple)
                {
                    return ComposeAcDc(OptionLabel(setting, tuple.Item1), OptionLabel(setting, tuple.Item2), hasBattery);
                }

                if (value is IReadOnlyDictionary<string, object?> dict)
                {
                    if (dict.TryGetValue("ACValue", out var acRaw)
                        && dict.TryGetValue("DCValue", out var dcRaw)
                        && TryToInt(acRaw) is { } ac
                        && TryToInt(dcRaw) is { } dc)
                    {
                        return ComposeAcDc(OptionLabel(setting, ac), OptionLabel(setting, dc), hasBattery);
                    }

                    return string.Join(", ", dict.Select(pair => $"{pair.Key}={pair.Value}"));
                }

                return value?.ToString() ?? "Custom";

            case ControlKind.Slider:
                var isPowerCfg = setting.Targets.OfType<PowerCfgTarget>().Any();
                if (!isPowerCfg)
                {
                    var plain = value switch
                    {
                        int i => i,
                        long l => unchecked((int)l),
                        _ => (int?)null,
                    };
                    if (plain is { } number)
                    {
                        return FormatWithUnits(number, setting.Numeric?.Units);
                    }
                }

                if (value is AcDcNumber systemValues)
                {
                    var choiceUnits = RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting);
                    return FormatPowerNumeric(
                        choiceUnits,
                        PowerCfgValues.ToDisplay(systemValues.Ac, choiceUnits),
                        PowerCfgValues.ToDisplay(systemValues.Dc, choiceUnits),
                        hasBattery);
                }

                if (value is IReadOnlyDictionary<string, object?> acdc
                    && acdc.TryGetValue("ACValue", out var acDisplay)
                    && acdc.TryGetValue("DCValue", out var dcDisplay))
                {
                    return isPowerCfg
                        ? FormatPowerNumeric(RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting), acDisplay, dcDisplay, hasBattery)
                        : ComposeAcDc(acDisplay?.ToString() ?? string.Empty, dcDisplay?.ToString() ?? string.Empty, hasBattery);
                }

                if (isPowerCfg && TryToInt(value) is { } both)
                {
                    var units = RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting);
                    var display = PowerCfgValues.ToDisplay(both, units);
                    return FormatPowerNumeric(units, display, display, hasBattery);
                }

                return value?.ToString() ?? "Custom";

            case ControlKind.TextBox:
            case ControlKind.List:
                return value switch
                {
                    string text => text,
                    null => "Custom",
                    _ => value.ToString() ?? "Custom",
                };

            case ControlKind.CheckBox:
                return enable ? "Checked" : "Unchecked";

            default:
                return enable ? "On" : "Off";
        }
    }

    public static string FormatBefore(Setting setting, SettingStateResult state, bool hasBattery)
    {
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(state);

        var ac = state.AcValue;
        var dc = state.DcValue;

        if (setting.Control == ControlKind.Slider
            && setting.Targets.OfType<PowerCfgTarget>().Any()
            && ac.HasValue && dc.HasValue)
        {
            var units = RecommendedSettingsResolver.GetPowerCfgDisplayUnits(setting);
            return FormatPowerNumeric(
                units,
                PowerCfgValues.ToDisplay(ac.Value, units),
                PowerCfgValues.ToDisplay(dc.Value, units),
                hasBattery);
        }

        if (setting.Control == ControlKind.Selection
            && setting.Targets.OfType<PowerCfgTarget>().Any()
            && ac.HasValue && dc.HasValue)
        {
            var acIndex = PowerCfgValues.OptionIndex(setting, ac.Value) ?? -1;
            var dcIndex = PowerCfgValues.OptionIndex(setting, dc.Value) ?? -1;
            return ComposeAcDc(OptionLabel(setting, acIndex), OptionLabel(setting, dcIndex), hasBattery);
        }

        if (setting.Control == ControlKind.KeyedSelection)
        {
            return FormatState(setting, state.IsEnabled, state.DynamicSelection, hasBattery, state.DynamicOptions);
        }

        return FormatState(setting, state.IsEnabled, state.CurrentValue, hasBattery);
    }

    private static string OptionLabel(Setting setting, int index)
        => index >= 0 && index < setting.States.Count ? setting.States[index].DisplayCaption : "Custom";

    private static string ComposeAcDc(string ac, string dc, bool hasBattery)
        => hasBattery ? $"AC: {ac}, DC: {dc}" : $"AC: {ac}";

    private static string FormatPowerNumeric(string? units, object? ac, object? dc, bool hasBattery)
        => string.IsNullOrEmpty(units)
            ? ComposeAcDc(Convert.ToString(ac, CultureInfo.InvariantCulture) ?? string.Empty, Convert.ToString(dc, CultureInfo.InvariantCulture) ?? string.Empty, hasBattery)
            : ComposeAcDc($"{ac} {units}", $"{dc} {units}", hasBattery);

    private static string FormatWithUnits(int value, string? units)
        => string.IsNullOrEmpty(units)
            ? value.ToString(CultureInfo.InvariantCulture)
            : $"{value.ToString(CultureInfo.InvariantCulture)} {units}";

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
