using System.Globalization;

namespace AkariOS.Core.Settings;

/// <summary>Maps option sources to their providers for keyed selections (power plans, pictures, colors, ...).</summary>
public sealed class OptionProviderRegistry : IOptionProviderRegistry
{
    private readonly Dictionary<OptionSource, IOptionProvider> _providers = new();

    public OptionProviderRegistry Add(OptionSource source, IOptionProvider provider)
    {
        _providers[source] = provider ?? throw new ArgumentNullException(nameof(provider));
        return this;
    }

    public IOptionProvider? For(OptionSource source) => _providers.GetValueOrDefault(source);

    /// <summary>The providers used by the built-in catalog.</summary>
    public static OptionProviderRegistry CreateDefault()
    {
        var timeRegion = new TimeRegionOptionProvider();
        var registry = new OptionProviderRegistry()
            .Add(OptionSource.PowerPlans, new PowerPlansOptionProvider())
            .Add(OptionSource.Pictures, new PicturesOptionProvider())
            .Add(OptionSource.Colors, new ColorsOptionProvider());
        foreach (var source in TimeRegionOptionProvider.Sources)
        {
            registry.Add(source, timeRegion);
        }

        return registry;
    }
}

/// <summary>
/// Options for the power plan keyed selection: the built-in plans (flagged when not installed yet) followed by
/// any custom plans installed on the machine. Selecting a plan activates it through a <see cref="PowerPlanEffect"/>.
/// </summary>
public sealed class PowerPlansOptionProvider : IOptionCatalogProvider
{
    public bool Accepts(Setting setting, string key) => Guid.TryParse(key, out _);

    public object? ValueFor(OptionValue part, string key) => key;

    public Effect? EffectFor(Setting setting, string key)
        => Guid.TryParse(key, out var guid) ? new PowerPlanEffect(guid.ToString("D")) : null;

    public IReadOnlyList<DynamicOption> Options(Setting setting, IDetectionContext context)
    {
        var installed = context.InstalledPowerPlans();
        var installedByGuid = new Dictionary<string, DynamicOption>(StringComparer.OrdinalIgnoreCase);
        foreach (var option in installed)
        {
            if (Guid.TryParse(option.Value, out _))
            {
                installedByGuid.TryAdd(option.Value, option);
            }
        }

        var result = new List<DynamicOption>();
        foreach (var plan in PowerPlanCatalog.BuiltIn)
        {
            result.Add(installedByGuid.TryGetValue(plan.Guid, out var option)
                ? option
                : new DynamicOption(plan.Name, plan.Guid, ExistsOnSystem: false));
        }

        foreach (var option in installed)
        {
            if (Guid.TryParse(option.Value, out _) && PowerPlanCatalog.Find(option.Value) is null)
            {
                result.Add(option);
            }
        }

        return result;
    }

    public string? CurrentKey(Setting setting, IDetectionContext context)
        => context.ActivePowerPlanGuid()?.ToLowerInvariant();
}

/// <summary>
/// Options for the desktop picture keyed selection: stock Windows wallpapers that exist on disk, the current
/// wallpaper and pictures Windows remembers in its wallpaper history.
/// </summary>
public sealed class PicturesOptionProvider : IOptionCatalogProvider
{
    private const string DesktopKey = @"HKEY_CURRENT_USER\Control Panel\Desktop";
    private const string WallpapersKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";

    private static readonly (string Path, string Label)[] StockPictures =
    [
        (@"C:\Windows\Web\Wallpaper\Windows\img0.jpg", "Windows 11 (light)"),
        (@"C:\Windows\Web\Wallpaper\Windows\img19.jpg", "Windows 11 (dark)"),
        (@"C:\Windows\Web\4K\Wallpaper\Windows\img0_3840x2160.jpg", "Windows 10 (4K)"),
    ];

    public bool Accepts(Setting setting, string key) => LocalPath.IsLocal(key);

    public object? ValueFor(OptionValue part, string key) => key;

    public Effect? EffectFor(Setting setting, string key) => null;

    public IReadOnlyList<DynamicOption> Options(Setting setting, IDetectionContext context)
    {
        var options = new List<DynamicOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? path, string? label = null, bool requireExists = false)
        {
            if (string.IsNullOrWhiteSpace(path) || !LocalPath.IsLocal(path) || !seen.Add(path))
            {
                return;
            }

            var exists = context.FileExists(path);
            if (requireExists && !exists)
            {
                return;
            }

            var text = label ?? Path.GetFileName(path);
            options.Add(new DynamicOption(string.IsNullOrEmpty(text) ? path : text, path, exists));
        }

        foreach (var (path, label) in StockPictures)
        {
            Add(path, label, requireExists: true);
        }

        Add(ReadWallpaper(context));
        Add(context.GetValue(WallpapersKey, "CurrentWallpaperPath") as string);
        for (var i = 0; i < 5; i++)
        {
            Add(context.GetValue(WallpapersKey, $"BackgroundHistoryPath{i}") as string);
        }

        return options;
    }

    public string? CurrentKey(Setting setting, IDetectionContext context)
    {
        var path = ReadWallpaper(context);
        return string.IsNullOrWhiteSpace(path) || !LocalPath.IsLocal(path) ? null : path;
    }

    private static string? ReadWallpaper(IDetectionContext context)
        => context.GetValue(DesktopKey, "WallPaper") as string;
}

/// <summary>
/// Options for the desktop solid-color keyed selection. Keys are "#RRGGBB"; Windows stores the value as
/// "R G B" under Control Panel\Colors\Background.
/// </summary>
public sealed class ColorsOptionProvider : IOptionCatalogProvider
{
    private const string ColorsKey = @"HKEY_CURRENT_USER\Control Panel\Colors";

    public bool Accepts(Setting setting, string key) => TryParseHex(key, out _, out _, out _);

    public object? ValueFor(OptionValue part, string key)
    {
        if (part == OptionValue.Color && TryParseHex(key, out var r, out var g, out var b))
        {
            return $"{r} {g} {b}";
        }

        return key;
    }

    public Effect? EffectFor(Setting setting, string key) => null;

    public IReadOnlyList<DynamicOption> Options(Setting setting, IDetectionContext context)
    {
        var options = new List<DynamicOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string key)
        {
            if (TryParseHex(key, out var r, out var g, out var b))
            {
                var normalized = $"#{r:X2}{g:X2}{b:X2}";
                if (seen.Add(normalized))
                {
                    options.Add(new DynamicOption(normalized, normalized));
                }
            }
        }

        foreach (var key in setting.Options?.Keys ?? [])
        {
            Add(key);
        }

        if (CurrentKey(setting, context) is { } current)
        {
            Add(current);
        }

        return options;
    }

    public string? CurrentKey(Setting setting, IDetectionContext context)
    {
        if (context.GetValue(ColorsKey, "Background") is not string raw || string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3
            || !byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)
            || !byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g)
            || !byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        {
            return null;
        }

        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private static bool TryParseHex(string? text, out byte r, out byte g, out byte b)
    {
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
        }

        return trimmed.Length == 6
               && byte.TryParse(trimmed[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
               && byte.TryParse(trimmed[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
               && byte.TryParse(trimmed[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
    }
}
