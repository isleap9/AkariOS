using System.Globalization;
using System.Text.RegularExpressions;

namespace AkariOS.Core.Settings;

public sealed record ContextValue(PowerContext Context, int Value);

/// <summary>Separate AC and DC values, in system units, for a powercfg slider or an asymmetric selection.</summary>
public readonly record struct AcDcNumber(int Ac, int Dc);

/// <summary>Slider metadata. Values are in display units; powercfg stores system units.</summary>
public sealed record Numeric
{
    public required int Min { get; init; }

    public required int Max { get; init; }

    public string? Units { get; init; }

    public IReadOnlyList<ContextValue> Recommended { get; init; } = [];

    public IReadOnlyList<ContextValue> WindowsDefault { get; init; } = [];
}

public abstract record TextRule(string Pattern, bool UpperCase, string Message)
{
    public string Normalize(string value)
    {
        var trimmed = value.Trim();
        return UpperCase ? trimmed.ToUpperInvariant() : trimmed;
    }

    public bool Matches(string value)
        => Regex.IsMatch(Normalize(value), Pattern, RegexOptions.CultureInvariant);
}

/// <summary>Exact-form text rule for live inputs (no answer-file variable substitution).</summary>
public sealed record PatternRule(string Pattern, bool UpperCase, string Message)
    : TextRule(Pattern, UpperCase, Message);

public enum PickerKind
{
    None,
    Folder,
    File,
}

public sealed record TextBoxSpec(
    TextRule Rule,
    string? Default = null,
    string? SeedKey = null,
    PickerKind Picker = PickerKind.None,
    string? Placeholder = null);

public enum FieldKind
{
    Text,
    Password,
    Selection,
    CheckBox,
    File,
}

public sealed record FieldSpec(
    string Key,
    FieldKind Kind,
    string Label,
    TextRule? Rule = null,
    IReadOnlyList<string>? Options = null,
    string? Tooltip = null,
    string? Default = null,
    bool OneRowOnly = false,
    bool MultiLine = false,
    IReadOnlyList<BuildRange>? Builds = null,
    FieldCondition? OnlyWhen = null,
    FileFilter? Filter = null);

/// <summary>Shows a field only while the referenced choice field is on one of the listed option indexes.</summary>
public sealed record FieldCondition(string FieldKey, params int[] OptionIndexes);

/// <summary>Filter offered by a file picker field, such as "Executable" with "*.exe;*.msi".</summary>
public sealed record FileFilter(string Name, string Pattern);

public sealed record ListSpec(
    IReadOnlyList<FieldSpec> Fields,
    string? AddLabel = null,
    string? RemoveLabel = null,
    bool CanBeEmpty = false);

public enum OptionSource
{
    PowerPlans,
    TimeZones,
    KeyboardLayouts,
    RegionalFormats,
    SystemLocales,
    Countries,
    Pictures,
    Colors,
    DisplayLanguages,
    LocaleValues,
    VolumeLabels,
}

/// <summary>The part of a keyed option that a target writes.</summary>
public enum OptionValue
{
    Key,
    Color,
    LocaleId,
    DecimalSeparator,
    GroupSeparator,
    ListSeparator,
    ShortDate,
    LongDate,
    LongTime,
    ShortTime,
    FirstDayOfWeek,
    MeasurementSystem,
    CurrencyDecimalSeparator,
    CurrencyGroupSeparator,
    CurrencySymbol,
    NegativeSign,
    GroupSizes,
    CurrencyGroupSizes,
    CurrencyDecimalDigits,
    CurrencyPositivePattern,
    CurrencyNegativePattern,
    NumberNegativePattern,
    AmDesignator,
    PmDesignator,
    DateSeparator,
    TimeSeparator,
    YearMonth,
    DateOrder,
    HourClock,
    HourLeadingZero,
    TimeMarkerPosition,
    FirstWeekOfYear,
    SystemLocaleId,
    AnsiCodePage,
    OemCodePage,
    MacCodePage,
    GeoId,
    DecimalDigits,
    LeadingZero,
    CountryCode,
    PaperSize,
    CalendarType,
    AbbreviatedLanguage,
    NativeDigits,
    DigitSubstitution,
    PositiveSign,
}

/// <summary>Runtime options for a keyed selection; supplied by an option provider.</summary>
public sealed record DynamicOption(string Label, string Value, bool ExistsOnSystem = true, bool CanDelete = false);

/// <summary>Describes where a KeyedSelection's choices come from and how one is written.</summary>
public sealed record OptionList(OptionSource Source)
{
    /// <summary>Registry key whose subkeys are the options (for machine-supplied lists).</summary>
    public string? Path { get; init; }

    /// <summary>Value under each option subkey that captions it.</summary>
    public string? LabelValue { get; init; }

    /// <summary>Options every PC is offered, ahead of machine-supplied ones.</summary>
    public IReadOnlyList<string> Keys { get; init; } = [];

    /// <summary>Which locale value a LocaleValues list offers.</summary>
    public OptionValue? Value { get; init; }

    public string? NoChoiceLabel { get; init; }

    public string? SingleOptionWarning { get; init; }
}

/// <summary>Resolves and writes keyed options (power plans, time zones, pictures, colors, ...).</summary>
public interface IOptionProvider
{
    bool Accepts(Setting setting, string key);

    object? ValueFor(OptionValue part, string key);

    Effect? EffectFor(Setting setting, string key);
}

public interface IOptionProviderRegistry
{
    IOptionProvider? For(OptionSource source);
}

/// <summary>Option provider that can also list choices and report the machine's current key for detection.</summary>
public interface IOptionCatalogProvider : IOptionProvider
{
    IReadOnlyList<DynamicOption> Options(Setting setting, IDetectionContext context);

    string? CurrentKey(Setting setting, IDetectionContext context);
}

/// <summary>Shared no-op logger for pure services whose log is optional.</summary>
internal sealed class NullLog : AkariOS.Core.Abstractions.IAkariLogService
{
    public static NullLog Instance { get; } = new();

    public void Info(string message)
    {
    }

    public void Warning(string message)
    {
    }

    public void Error(string message, Exception? exception = null)
    {
    }
}

public static class KeyedOptions
{
    public static string? KeyOf(Setting setting, SettingState state)
    {
        var target = setting.Targets
            .OfType<RegTarget>()
            .FirstOrDefault(t => !t.ReadOnly && !t.ApplyOnly && t.From == OptionValue.Key);

        return target is not null
               && state.Set.TryGetValue(target.Key, out var value)
               && value.WritePayload is string key
            ? key
            : null;
    }

    /// <summary>Builds the state-value map for a chosen key across the setting's writable registry targets.</summary>
    public static IReadOnlyDictionary<string, StateValue>? SetFor(Setting setting, string key, IOptionProvider provider)
    {
        if (!provider.Accepts(setting, key))
        {
            return null;
        }

        var set = new Dictionary<string, StateValue>(StringComparer.Ordinal);
        foreach (var target in setting.Targets.OfType<RegTarget>().Where(t => !t.ReadOnly))
        {
            var value = target.From == OptionValue.Key ? key : provider.ValueFor(target.From, key);
            if (value is not null)
            {
                set[target.Key] = StateValue.Of(value);
            }
        }

        return set;
    }
}

public static class PowerCfgValues
{
    /// <summary>Converts a raw powercfg value to the display unit named by <paramref name="units"/>.</summary>
    public static int ToDisplay(int systemValue, string? units) => units?.ToLowerInvariant() switch
    {
        "minutes" => systemValue / 60,
        "hours" => systemValue / 3600,
        _ => systemValue,
    };

    /// <summary>Converts a display-unit value back to the raw powercfg value.</summary>
    public static int ToSystem(int displayValue, string? units) => units?.ToLowerInvariant() switch
    {
        "minutes" => displayValue * 60,
        "hours" => displayValue * 3600,
        _ => displayValue,
    };

    public static int? OptionIndex(Setting setting, int? rawValue)
    {
        if (rawValue is not { } raw)
        {
            return null;
        }

        if (setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault() is not { } target)
        {
            return null;
        }

        for (var i = 0; i < setting.States.Count; i++)
        {
            if (setting.States[i].Set.TryGetValue(target.Key, out var value) && value.Matches(raw, present: true))
            {
                return i;
            }
        }

        return null;
    }
}

public static class LocalPath
{
    /// <summary>
    /// True for a fully qualified path on a local volume. UNC paths and device paths (both start with two separators)
    /// are rejected so folder inputs can never make Windows open a network connection.
    /// </summary>
    public static bool IsLocal(string path)
        => Path.IsPathFullyQualified(path)
           && !(path.Length >= 2 && IsSeparator(path[0]) && IsSeparator(path[1]));

    private static bool IsSeparator(char c) => c is '\\' or '/';
}
