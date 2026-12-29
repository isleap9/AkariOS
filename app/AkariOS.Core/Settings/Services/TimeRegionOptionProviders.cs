using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace AkariOS.Core.Settings;

/// <summary>
/// Keyed options for time, region and language settings: time zones, keyboard layouts, regional formats,
/// system locales, countries, display languages and the values a regional format writes. Reads the machine
/// through the detection context; the provider never changes anything.
/// </summary>
public sealed class TimeRegionOptionProvider : IOptionCatalogProvider
{
    private const int NoLcid = 0x1000;
    private const int CodePageSentinel = 3;
    private const int MacRomanCodePage = 10000;
    private const int MaxTimeZoneIdLength = 127;
    private const int MaxLocaleValueLength = 80;
    private const string TimeZoneIdPunctuation = " ()+-.";
    private const string NlsLanguagePath = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Nls\Language";

    private static readonly Lazy<CultureSet> CultureLists = new(() => new CultureSet(), LazyThreadSafetyMode.ExecutionAndPublication);

    // Windows locale information constants (LCTYPE). These select which locale value GetLocaleInfoEx returns.
    private static readonly Dictionary<OptionValue, uint> LocaleTypes = new()
    {
        [OptionValue.DecimalSeparator] = 0x0000000E,
        [OptionValue.GroupSeparator] = 0x0000000F,
        [OptionValue.ListSeparator] = 0x0000000C,
        [OptionValue.ShortDate] = 0x0000001F,
        [OptionValue.LongDate] = 0x00000020,
        [OptionValue.LongTime] = 0x00001003,
        [OptionValue.ShortTime] = 0x00000079,
        [OptionValue.FirstDayOfWeek] = 0x0000100C,
        [OptionValue.MeasurementSystem] = 0x0000000D,
        [OptionValue.CurrencyDecimalSeparator] = 0x00000016,
        [OptionValue.CurrencyGroupSeparator] = 0x00000017,
        [OptionValue.CurrencySymbol] = 0x00000014,
        [OptionValue.NegativeSign] = 0x00000051,
        [OptionValue.GroupSizes] = 0x00000010,
        [OptionValue.CurrencyGroupSizes] = 0x00000018,
        [OptionValue.CurrencyDecimalDigits] = 0x00000019,
        [OptionValue.CurrencyPositivePattern] = 0x0000001B,
        [OptionValue.CurrencyNegativePattern] = 0x0000001C,
        [OptionValue.NumberNegativePattern] = 0x00001010,
        [OptionValue.FirstWeekOfYear] = 0x0000100D,
        [OptionValue.AmDesignator] = 0x00000028,
        [OptionValue.PmDesignator] = 0x00000029,
        [OptionValue.DateSeparator] = 0x0000001D,
        [OptionValue.TimeSeparator] = 0x0000001E,
        [OptionValue.YearMonth] = 0x00001006,
        [OptionValue.DateOrder] = 0x00000021,
        [OptionValue.HourClock] = 0x00000023,
        [OptionValue.HourLeadingZero] = 0x00000025,
        [OptionValue.TimeMarkerPosition] = 0x00001005,
        [OptionValue.DecimalDigits] = 0x00000011,
        [OptionValue.LeadingZero] = 0x00000012,
        [OptionValue.CountryCode] = 0x00000005,
        [OptionValue.PaperSize] = 0x0000100A,
        [OptionValue.CalendarType] = 0x00001009,
        [OptionValue.AbbreviatedLanguage] = 0x00000003,
        [OptionValue.NativeDigits] = 0x00000013,
        [OptionValue.DigitSubstitution] = 0x00001014,
        [OptionValue.PositiveSign] = 0x00000050,
    };

    /// <summary>The option sources this provider answers for.</summary>
    public static IReadOnlyList<OptionSource> Sources { get; } =
    [
        OptionSource.TimeZones,
        OptionSource.KeyboardLayouts,
        OptionSource.RegionalFormats,
        OptionSource.SystemLocales,
        OptionSource.Countries,
        OptionSource.LocaleValues,
        OptionSource.DisplayLanguages,
    ];

    public bool Accepts(Setting setting, string key)
    {
        var source = setting.Options?.Source ?? throw new ArgumentException("Setting has no option list.", nameof(setting));
        return source switch
        {
            OptionSource.TimeZones => IsTimeZoneId(key),
            OptionSource.KeyboardLayouts => IsLayoutId(key),
            OptionSource.RegionalFormats => CultureLists.Value.ByCultureName.ContainsKey(key),
            OptionSource.SystemLocales => CultureLists.Value.SystemLocaleByName.ContainsKey(key),
            OptionSource.Countries => CultureLists.Value.RegionByCode.ContainsKey(key),
            OptionSource.LocaleValues => key.Length is > 0 and <= MaxLocaleValueLength && !key.Any(char.IsControl),
            OptionSource.DisplayLanguages => TryCulture(key) is not null,
            _ => false,
        };
    }

    public object? ValueFor(OptionValue part, string key)
    {
        if (part is OptionValue.Key or OptionValue.Color)
        {
            return key;
        }

        if (part == OptionValue.GeoId)
        {
            return CultureLists.Value.RegionByCode.TryGetValue(key, out var region)
                ? region.GeoId.ToString(CultureInfo.InvariantCulture)
                : null;
        }

        if (LocaleTypes.TryGetValue(part, out var lcType))
        {
            return ReadLocaleInfo(key, lcType);
        }

        return CultureLists.Value.ByCultureName.TryGetValue(key, out var culture)
            ? CultureValue(culture, part)
            : null;
    }

    public Effect? EffectFor(Setting setting, string key)
    {
        var list = setting.Options;
        return list?.Source switch
        {
            OptionSource.TimeZones when IsTimeZoneId(key) =>
                new ScriptEffect($"tzutil.exe /s '{key}'", RunContext.System),
            OptionSource.KeyboardLayouts when IsLayoutId(key) =>
                new RegContentEffect(RemoveLayoutSubstitute(setting, key)),
            OptionSource.DisplayLanguages when list.Path is not null && TryCulture(key) is not null =>
                new RegContentEffect(DisplayLanguageImport(setting, key)),
            _ => null,
        };
    }

    public IReadOnlyList<DynamicOption> Options(Setting setting, IDetectionContext context)
    {
        var list = setting.Options ?? throw new ArgumentException("Setting has no option list.", nameof(setting));
        var cultures = CultureLists.Value;
        switch (list.Source)
        {
            case OptionSource.TimeZones:
                return TimeZoneOptions(list, context);
            case OptionSource.KeyboardLayouts:
                return KeyboardLayoutOptions(list, context);
            case OptionSource.RegionalFormats:
                return cultures.FormatOptions;
            case OptionSource.SystemLocales:
                return cultures.SystemLocaleOptions;
            case OptionSource.Countries:
                return cultures.CountryOptions;
            case OptionSource.LocaleValues:
                return LocaleValueOptions(list, cultures);
            case OptionSource.DisplayLanguages:
                return DisplayLanguageOptions(list, context, cultures);
            default:
                throw new ArgumentOutOfRangeException(nameof(setting), list.Source, "Not a time, region or language option source.");
        }
    }

    public string? CurrentKey(Setting setting, IDetectionContext context)
    {
        var list = setting.Options ?? throw new ArgumentException("Setting has no option list.", nameof(setting));
        var cultures = CultureLists.Value;
        return list.Source switch
        {
            OptionSource.TimeZones => TextOf(RegTargetReader.Read(setting, "TimeZoneKeyName", context)),
            OptionSource.KeyboardLayouts => CurrentLayout(setting, context),
            OptionSource.RegionalFormats => TextOf(RegTargetReader.Read(setting, "LocaleName", context)),
            OptionSource.SystemLocales => CurrentSystemLocale(setting, context, cultures),
            OptionSource.Countries => CurrentCountry(setting, context, cultures),
            OptionSource.LocaleValues => CurrentLocaleValue(setting, context),
            OptionSource.DisplayLanguages => list.Path is null ? null : CurrentDisplayLanguage(setting, context, list.Path),
            _ => null,
        };
    }

    private static bool IsTimeZoneId(string key)
        => key.Length is > 0 and <= MaxTimeZoneIdLength
           && key.All(c => char.IsAsciiLetterOrDigit(c) || TimeZoneIdPunctuation.Contains(c));

    private static bool IsLayoutId(string key) => key.Length == 8 && key.All(char.IsAsciiHexDigit);

    private static string RemoveLayoutSubstitute(Setting setting, string layoutId)
    {
        var path = setting.Targets.OfType<RegTarget>().First(t => t.Key == "Substitutes").Paths[0];
        return $"Windows Registry Editor Version 5.00\r\n\r\n[{path}]\r\n\"{layoutId}\"=-\r\n";
    }

    private static string DisplayLanguageImport(Setting setting, string language)
    {
        var path = setting.Targets.OfType<RegTarget>().First(t => t.ValueName == "PreferredUILanguages").Paths[0];
        var bytes = Encoding.Unicode.GetBytes(language + "\0\0");
        var hex = string.Join(",", bytes.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        return $"Windows Registry Editor Version 5.00\r\n\r\n[{path}]\r\n\"PreferredUILanguages\"=hex(7):{hex}\r\n";
    }

    private static List<DynamicOption> TimeZoneOptions(OptionList list, IDetectionContext context)
    {
        if (list.Path is null || list.LabelValue is null)
        {
            return [];
        }

        var zones = new List<(DynamicOption Option, int? Bias)>();
        foreach (var zone in context.GetSubKeyNames(list.Path))
        {
            var zoneKey = $@"{list.Path}\{zone}";
            if (context.GetValue(zoneKey, list.LabelValue) is string caption && caption.Length > 0)
            {
                zones.Add((new DynamicOption(caption, zone), ReadBias(context.GetValue(zoneKey, "TZI") as byte[])));
            }
        }

        // Ascending UTC offset first, then caption. TZI opens with Bias in minutes where UTC = local + Bias.
        return zones
            .OrderByDescending(entry => entry.Bias.HasValue ? entry.Bias.Value : int.MinValue)
            .ThenBy(entry => entry.Option.Label, StringComparer.Ordinal)
            .Select(entry => entry.Option)
            .ToList();
    }

    private static int? ReadBias(byte[]? tzi)
        => tzi is { Length: >= 4 } ? BitConverter.ToInt32(tzi, 0) : null;

    private static List<DynamicOption> KeyboardLayoutOptions(OptionList list, IDetectionContext context)
    {
        if (list.Path is null || list.LabelValue is null)
        {
            return [];
        }

        var options = new List<DynamicOption>();
        foreach (var layoutId in context.GetSubKeyNames(list.Path))
        {
            if (context.GetValue($@"{list.Path}\{layoutId}", list.LabelValue) is string caption && caption.Length > 0)
            {
                options.Add(new DynamicOption(caption, layoutId));
            }
        }

        return options
            .OrderBy(option => option.Label, StringComparer.CurrentCulture)
            .ThenBy(option => option.Value, StringComparer.Ordinal)
            .ToList();
    }

    private static string? CurrentLayout(Setting setting, IDetectionContext context)
    {
        if (TextOf(RegTargetReader.Read(setting, "Preload1", context)) is not { } preload)
        {
            return null;
        }

        var substitutesPath = setting.Targets.OfType<RegTarget>().First(t => t.Key == "Substitutes").Paths[0];
        return TextOf(context.GetValue(substitutesPath, preload)) ?? preload;
    }

    private static string? CurrentSystemLocale(Setting setting, IDetectionContext context, CultureSet cultures)
    {
        if (RegTargetReader.Read(setting, "Default", context) is not string raw
            || !int.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lcid))
        {
            return null;
        }

        return cultures.Cultures.FirstOrDefault(culture => culture.LCID != NoLcid && culture.LCID == lcid)?.Name;
    }

    private static string? CurrentCountry(Setting setting, IDetectionContext context, CultureSet cultures)
    {
        if (RegTargetReader.Read(setting, "Nation", context) is { } nation
            && int.TryParse(nation.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var geoId)
            && cultures.Regions.FirstOrDefault(region => region.GeoId == geoId) is { } byGeoId)
        {
            return byGeoId.TwoLetterISORegionName;
        }

        return TextOf(RegTargetReader.Read(setting, "Name", context));
    }

    private static string? CurrentLocaleValue(Setting setting, IDetectionContext context)
    {
        var target = setting.Targets.OfType<RegTarget>().FirstOrDefault(t => !t.ReadOnly);
        return target is null ? null : TextOf(RegTargetReader.Read(target, context));
    }

    private static string? CurrentDisplayLanguage(Setting setting, IDetectionContext context, string installedPath)
    {
        var preferred = RegTargetReader.Read(setting, "PreferredUILanguages", context);
        var preferredName = preferred switch
        {
            string[] { Length: > 0 } values => TryCulture(values[0])?.Name,
            string single => TryCulture(single)?.Name,
            _ => null,
        };
        if (preferredName is not null)
        {
            return preferredName;
        }

        string? onlyInstalled = null;
        var installedCount = 0;
        foreach (var name in context.GetSubKeyNames(installedPath))
        {
            if (TryCulture(name) is not { } culture)
            {
                continue;
            }

            if (++installedCount > 1)
            {
                break;
            }

            onlyInstalled = culture.Name;
        }

        if (installedCount == 1)
        {
            return onlyInstalled;
        }

        if (installedCount > 1
            && context.GetValue(NlsLanguagePath, "InstallLanguage") is string installLanguage
            && TryCulture(installLanguage) is { } installCulture)
        {
            return installCulture.Name;
        }

        return null;
    }

    private static List<DynamicOption> LocaleValueOptions(OptionList list, CultureSet cultures)
    {
        var part = list.Value ?? throw new InvalidOperationException("A locale value list needs the value it offers.");
        var written = cultures.ValuesFor(part, ValueOf);
        return list.Keys
            .Concat(written)
            .Distinct(StringComparer.Ordinal)
            .Select(value => new DynamicOption(value, value))
            .ToList();
    }

    private static List<DynamicOption> DisplayLanguageOptions(OptionList list, IDetectionContext context, CultureSet cultures)
    {
        if (list.Path is null)
        {
            return cultures.FormatOptions.ToList();
        }

        var installed = new List<DynamicOption>();
        foreach (var name in context.GetSubKeyNames(list.Path))
        {
            if (TryCulture(name) is { } culture)
            {
                installed.Add(new DynamicOption(culture.DisplayName, culture.Name));
            }
        }

        installed.Sort((left, right) => string.Compare(left.Label, right.Label, StringComparison.CurrentCulture));
        return installed;
    }

    private static readonly Func<OptionValue, string, string?> ValueOf = static (part, key) =>
        part is OptionValue.Key or OptionValue.Color
            ? key
            : LocaleTypes.TryGetValue(part, out var lcType)
                ? ReadLocaleInfo(key, lcType)
                : CultureLists.Value.ByCultureName.TryGetValue(key, out var culture)
                    ? CultureValue(culture, part)
                    : null;

    private static string? CultureValue(CultureInfo culture, OptionValue part)
    {
        var text = culture.TextInfo;
        return part switch
        {
            OptionValue.LocaleId => culture.LCID == NoLcid ? null : culture.LCID.ToString("X8", CultureInfo.InvariantCulture),
            OptionValue.SystemLocaleId => culture.LCID.ToString("X4", CultureInfo.InvariantCulture),
            OptionValue.AnsiCodePage => text.ANSICodePage.ToString(CultureInfo.InvariantCulture),
            OptionValue.OemCodePage => text.OEMCodePage.ToString(CultureInfo.InvariantCulture),
            OptionValue.MacCodePage => (text.MacCodePage > CodePageSentinel ? text.MacCodePage : MacRomanCodePage).ToString(CultureInfo.InvariantCulture),
            _ => null,
        };
    }

    private static string? ReadLocaleInfo(string cultureName, uint lcType)
    {
        try
        {
            var length = GetLocaleInfoEx(cultureName, lcType, null, 0);
            if (length <= 0)
            {
                return null;
            }

            var buffer = new char[length];
            var written = GetLocaleInfoEx(cultureName, lcType, buffer, length);
            return written > 0 ? new string(buffer, 0, written - 1) : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    private static string? TextOf(TargetReading reading)
        => reading.Present && reading.Value is string text && text.Length > 0 ? text : null;

    /// <summary>Null when the value is not a string; accepts any non-empty string.</summary>
    private static string? TextOf(object? value)
        => value is string text && text.Length > 0 ? text : null;

    private static CultureInfo? TryCulture(string name)
    {
        if (name.Length == 0)
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException)
        {
        }

        if (int.TryParse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lcid) && lcid != NoLcid)
        {
            try
            {
                return CultureInfo.GetCultureInfo(lcid);
            }
            catch (CultureNotFoundException)
            {
            }
        }

        return null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetLocaleInfoEx(string lpLocaleName, uint lcType, [Out] char[]? lpLCData, int cchData);

    private sealed class CultureSet
    {
        private readonly ConcurrentDictionary<OptionValue, string[]> _written = new();

        public CultureSet()
        {
            Cultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures);
            ByCultureName = new Dictionary<string, CultureInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var culture in Cultures)
            {
                ByCultureName.TryAdd(culture.Name, culture);
            }

            var systemCultures = Cultures.Where(IsUsableSystemLocale).ToArray();
            SystemLocaleByName = new Dictionary<string, CultureInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var culture in systemCultures)
            {
                SystemLocaleByName.TryAdd(culture.Name, culture);
            }

            Regions = CollectRegions(Cultures);
            RegionByCode = new Dictionary<string, RegionInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var region in Regions)
            {
                RegionByCode.TryAdd(region.TwoLetterISORegionName, region);
            }

            FormatOptions = ToOptions(Cultures);
            SystemLocaleOptions = ToOptions(systemCultures);
            CountryOptions = Regions
                .Select(region => new DynamicOption(region.DisplayName, region.TwoLetterISORegionName))
                .OrderBy(option => option.Label, StringComparer.CurrentCulture)
                .ToArray();
        }

        public CultureInfo[] Cultures { get; }

        public Dictionary<string, CultureInfo> ByCultureName { get; }

        public Dictionary<string, CultureInfo> SystemLocaleByName { get; }

        public RegionInfo[] Regions { get; }

        public Dictionary<string, RegionInfo> RegionByCode { get; }

        public DynamicOption[] FormatOptions { get; }

        public DynamicOption[] SystemLocaleOptions { get; }

        public DynamicOption[] CountryOptions { get; }

        public string[] ValuesFor(OptionValue part, Func<OptionValue, string, string?> valueOf)
            => _written.GetOrAdd(part, value => Cultures
                .Select(culture => valueOf(value, culture.Name))
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .Select(text => text!)
                .OrderBy(text => text, StringComparer.Ordinal)
                .ToArray());

        private static bool IsUsableSystemLocale(CultureInfo culture)
            => culture.LCID != NoLcid
               && culture.TextInfo.ANSICodePage > CodePageSentinel
               && culture.TextInfo.OEMCodePage > CodePageSentinel;

        private static DynamicOption[] ToOptions(IEnumerable<CultureInfo> cultures)
            => cultures
                .Select(culture => new DynamicOption(culture.DisplayName, culture.Name))
                .OrderBy(option => option.Label, StringComparer.CurrentCulture)
                .ToArray();

        private static RegionInfo[] CollectRegions(IEnumerable<CultureInfo> cultures)
        {
            var codes = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var culture in cultures)
            {
                if (RegionFor(culture.Name) is { } region && IsCountryCode(region.TwoLetterISORegionName))
                {
                    codes.Add(region.TwoLetterISORegionName);
                }
            }

            return codes.Select(RegionFor).OfType<RegionInfo>().ToArray();
        }

        private static bool IsCountryCode(string code) => code.Length == 2 && code.All(char.IsAsciiLetterUpper);

        private static RegionInfo? RegionFor(string name)
        {
            try
            {
                return new RegionInfo(name);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
