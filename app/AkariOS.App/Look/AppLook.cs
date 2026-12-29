using System.Windows;
using AkariOS.App.Shell;

namespace AkariOS.App.Look;

/// <summary>Loads the look's dictionaries into an application's resources (App.OnStartup, tests).</summary>
public static class AppLook
{
    private const string TypographyUri = "pack://application:,,,/AkariOS-Native;component/Look/Typography.xaml";
    private const string MotionUri = "pack://application:,,,/AkariOS-Native;component/Look/Motion.xaml";

    private static readonly string[] Files =
    [
        "pack://application:,,,/AkariOS-Native;component/Look/Controls.xaml",
        "pack://application:,,,/AkariOS-Native;component/Look/AppStyles.xaml",
        "pack://application:,,,/AkariOS-Native;component/Look/Icons.xaml",
    ];

    private static readonly string[] MotionKeys =
    [
        "Motion.Fast", "Motion.Base", "Motion.Slow", "Motion.Pill", "Motion.Stagger",
    ];

    /// <summary>The motion tokens, zeroed when Windows' animation effects are off (reduced motion): every storyboard's
    /// durations come from this dictionary, so controls parsed after it are instant too.</summary>
    internal static ResourceDictionary Motion(bool animate)
    {
        var dict = new ResourceDictionary { Source = new Uri(MotionUri, UriKind.Absolute) };
        if (!animate)
            foreach (var key in MotionKeys) dict[key] = new Duration(TimeSpan.Zero);
        return dict;
    }

    /// <summary>Index 0 is the theme (ThemeLook.Apply swaps it); adds the rest once.</summary>
    public static void Load(Application app)
    {
        if (app.Resources.MergedDictionaries.Count == 0) app.Resources.MergedDictionaries.Add(ThemeLook.Theme(true, Accent.Akari));
        Add(app, new Uri(TypographyUri, UriKind.Absolute));
        if (!app.Resources.MergedDictionaries.Any(d => d.Source == new Uri(MotionUri, UriKind.Absolute)))
            app.Resources.MergedDictionaries.Add(Motion(SystemParameters.ClientAreaAnimation));
        foreach (var uri in Files) Add(app, new Uri(uri, UriKind.Absolute));
    }

    private static void Add(Application app, Uri uri)
    {
        if (!app.Resources.MergedDictionaries.Any(d => d.Source == uri))
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = uri });
    }
}
