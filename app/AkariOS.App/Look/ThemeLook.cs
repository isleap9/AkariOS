using System.Windows;
using System.Windows.Media;
using AkariOS.App.Shell;
using AkariOS.Framework.Services;
using Microsoft.Win32;

namespace AkariOS.App.Look;

/// <summary>The WPF look's theme dictionaries (ADR 0018): Theme.Dark / Theme.Light, with the accent applied on top.</summary>
public static class ThemeLook
{
    private const string DarkUri = "pack://application:,,,/AkariOS-Native;component/Look/Theme.Dark.xaml";
    private const string LightUri = "pack://application:,,,/AkariOS-Native;component/Look/Theme.Light.xaml";

    /// <summary>Whether Windows is in its dark theme (the registry's AppsUseLightTheme, 0 = dark). Read only.</summary>
    public static bool SystemIsDark()
    {
        try
        {
            var v = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")?.GetValue("AppsUseLightTheme");
            return v is int i ? i == 0 : true;
        }
        catch { return true; }
    }

    public static bool IsDark(AppTheme theme) => theme switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        _ => SystemIsDark(),
    };

    /// <summary>A fresh theme dictionary with the accent (Akari crimson or the Windows accent) applied.</summary>
    public static ResourceDictionary Theme(bool dark, string accent)
    {
        var dict = new ResourceDictionary { Source = new Uri(dark ? DarkUri : LightUri, UriKind.Absolute) };
        ApplyAccent(dict, dark, accent);
        return dict;
    }

    /// <summary>Replaces the theme dictionary in the app's merged dictionaries (swapping it wholesale).</summary>
    public static void Apply(ResourceDictionary app, AppTheme theme, string accent)
    {
        var dark = IsDark(theme);
        var fresh = Theme(dark, accent);
        for (var i = 0; i < app.MergedDictionaries.Count; i++)
        {
            var src = app.MergedDictionaries[i].Source?.OriginalString ?? "";
            if (src.Contains("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase) || src.Contains("Theme.Light.xaml", StringComparison.OrdinalIgnoreCase))
            {
                app.MergedDictionaries[i] = fresh;
                return;
            }
        }
        app.MergedDictionaries.Insert(0, fresh);
    }

    private static SolidColorBrush Brush(Color c) => new(c);
    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    private static Color Lighten(Color c, double amount) => Color.FromRgb(
        (byte)Math.Clamp(c.R + (255 - c.R) * amount, 0, 255),
        (byte)Math.Clamp(c.G + (255 - c.G) * amount, 0, 255),
        (byte)Math.Clamp(c.B + (255 - c.B) * amount, 0, 255));
    private static Color Darken(Color c, double amount) => Color.FromRgb(
        (byte)Math.Clamp(c.R * (1 - amount), 0, 255),
        (byte)Math.Clamp(c.G * (1 - amount), 0, 255),
        (byte)Math.Clamp(c.B * (1 - amount), 0, 255));
    private static double Luminance(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    /// <summary>Puts Acc, AccH, AccP, AccT, AccText and AccSoft into the theme dictionary.</summary>
    public static void ApplyAccent(ResourceDictionary theme, bool dark, string accent)
    {
        if (accent == Accent.Akari) return; // the theme files carry Akari crimson, light and dark

        Color acc, text, on;
        if (accent == Accent.Windows)
        {
            var system = SystemParameters.WindowGlassColor;
            acc = Color.FromArgb(255, system.R, system.G, system.B);
            if (dark)
            {
                if (Luminance(acc) < 0.42) acc = Lighten(acc, 0.25);
                text = Lighten(acc, 0.38);
                on = Luminance(acc) > 0.55 ? Colors.Black : Colors.White;
            }
            else
            {
                if (Luminance(acc) > 0.72) acc = Darken(acc, 0.25);
                text = Darken(acc, 0.18);
                on = Colors.White;
            }
        }
        else
        {
            return;
        }

        theme["Acc"] = Brush(acc);
        theme["AccH"] = Brush(WithAlpha(acc, 0xE6));
        theme["AccP"] = Brush(WithAlpha(acc, 0xCC));
        theme["AccT"] = Brush(on);
        theme["AccText"] = Brush(text);
        theme["AccSoft"] = Brush(WithAlpha(acc, dark ? (byte)0x26 : (byte)0x14));
    }
}
