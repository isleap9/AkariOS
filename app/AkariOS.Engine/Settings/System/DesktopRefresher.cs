using System.Globalization;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Re-applies the desktop background after a change notification or shell restart. BackgroundType decides what
/// to show: 1 solid color, 2 slideshow, 3 Spotlight (shell-owned, never touched), otherwise a picture.
/// </summary>
public sealed class DesktopRefresher : IDesktopRefresher
{
    public const string WallpapersKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";
    public const string DesktopKey = @"HKEY_CURRENT_USER\Control Panel\Desktop";
    public const string ColorsKey = @"HKEY_CURRENT_USER\Control Panel\Colors";
    public const string SlideshowKey = @"HKEY_CURRENT_USER\Control Panel\Personalization\Desktop Slideshow";
    public const int DefaultIntervalMs = 1_800_000;

    private readonly IRegistryAccess _registry;
    private readonly ISystemParametersControl _systemParameters;
    private readonly ISlideshowSetter _slideshow;
    private readonly IAkariLogService _log;

    public DesktopRefresher(
        IRegistryAccess registry,
        ISystemParametersControl systemParameters,
        ISlideshowSetter slideshow,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _systemParameters = systemParameters ?? throw new ArgumentNullException(nameof(systemParameters));
        _slideshow = slideshow ?? throw new ArgumentNullException(nameof(slideshow));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public bool RefreshDesktop()
    {
        var kind = _registry.GetValue(WallpapersKey, "BackgroundType") as int?;
        _log.Info($"Refreshing the desktop background for BackgroundType={kind?.ToString() ?? "<absent>"}.");

        return kind switch
        {
            1 => RefreshColor(),
            2 => RefreshSlideshow(),
            // Spotlight's own task owns the picture; touching WallPaper would pin its image and end Spotlight.
            3 => true,
            _ => RefreshPicture(),
        };
    }

    /// <summary>Maps the registry WallpaperStyle/TileWallpaper pair to DESKTOP_WALLPAPER_POSITION.</summary>
    public static int WallpaperPosition(string? wallpaperStyle, string? tileWallpaper)
    {
        if (tileWallpaper == "1")
        {
            return 1;
        }

        return wallpaperStyle switch
        {
            "0" => 0,
            "2" => 2,
            "6" => 3,
            "22" => 5,
            _ => 4,
        };
    }

    /// <summary>Parses a "R G B" registry color into a COLORREF, or null when malformed.</summary>
    public static uint? ColorRefFromRegistry(string? text)
    {
        var parts = text?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts is not { Length: 3 }
            || !byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)
            || !byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g)
            || !byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        {
            return null;
        }

        return (uint)(r | (g << 8) | (b << 16));
    }

    private bool RefreshPicture()
    {
        string?[] candidates =
        [
            _registry.GetValue(DesktopKey, "WallPaper") as string,
            _registry.GetValue(WallpapersKey, "CurrentWallpaperPath") as string,
            _registry.GetValue(WallpapersKey, "BackgroundHistoryPath0") as string,
        ];

        if (candidates.FirstOrDefault(IsShowablePicture) is { } path)
        {
            return ShowPicture(path);
        }

        _log.Warning("No picture to show: WallPaper, CurrentWallpaperPath and the latest recent image do not name a local file.");
        return false;
    }

    private static bool IsShowablePicture(string? path)
        => path is { Length: > 0 }
           && !path.EndsWith("TranscodedWallpaper", StringComparison.OrdinalIgnoreCase)
           && File.Exists(path);

    private bool ShowPicture(string path)
    {
        _registry.SetValue(DesktopKey, "WallPaper", path, RegistryValueType.String);
        _registry.SetValue(WallpapersKey, "CurrentWallpaperPath", path, RegistryValueType.String);
        _registry.SetValue(WallpapersKey, "BackgroundType", 0, RegistryValueType.DWord);

        var ok = _systemParameters.SendWallpaperChange(path);
        if (ok)
        {
            _log.Info($"Wallpaper refreshed to '{path}'.");
        }
        else
        {
            _log.Warning($"SystemParametersInfo did not accept the wallpaper '{path}'.");
        }

        return ok;
    }

    private bool RefreshColor()
    {
        if (ColorRefFromRegistry(_registry.GetValue(ColorsKey, "Background") as string) is { } color)
        {
            _systemParameters.SetBackgroundColor(color);
        }

        // An empty wallpaper path takes the old picture off the desktop.
        return _systemParameters.SendWallpaperChange(string.Empty);
    }

    private bool RefreshSlideshow()
    {
        var folder = _slideshow.CurrentFolder();
        if (folder is null)
        {
            _log.Warning("No slideshow album is recorded, so there is nothing to play until one is chosen.");
            return false;
        }

        // The slideshow setter reads the saved interval, shuffle and fit values itself.
        return _slideshow.Set(folder);
    }
}
