using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace AkariOS.App.Look;

/// <summary>A Category's 18 px Lucide outline icon (from Look/Icons.xaml).</summary>
public sealed class CategoryIconConverter : IValueConverter
{
    public static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Gaming"] = "gamepad-2", ["Performance"] = "gauge", ["Power"] = "zap", ["Power plan"] = "zap",
        ["Privacy"] = "shield", ["Network"] = "wifi", ["Update"] = "refresh-cw", ["Updates"] = "refresh-cw",
        ["Security"] = "lock", ["Display"] = "monitor", ["Tuning"] = "sliders-horizontal", ["Graphics"] = "monitor",
        ["Input"] = "mouse", ["Accessibility"] = "eye", ["Apps"] = "layout-grid", ["Context menu"] = "list",
        ["Explorer"] = "folder", ["Notifications"] = "bell", ["Sound"] = "volume-2", ["Sounds"] = "volume-2",
        ["Start"] = "layout-grid", ["System"] = "cpu", ["Taskbar"] = "layout-grid", ["Theme"] = "palette",
        ["Features"] = "package", ["Scheduled tasks"] = "list", ["Services"] = "settings", ["Check"] = "shield-check",
        ["Cleanup"] = "trash-2", ["Startup"] = "play", ["Drivers"] = "package", ["Fixes"] = "wrench",
        ["Panels"] = "layout-grid", ["Refresh"] = "rotate-cw", ["Setup"] = "save",
        ["Optimize"] = "sliders-horizontal", ["Customize"] = "palette", ["Hardware"] = "cpu", ["Advanced"] = "shield",
        ["Tools"] = "wrench", ["Search"] = "search", ["Connections"] = "wifi", ["Desktop"] = "monitor",
        ["Quick toggles"] = "toggle-left",
    };

    public static Geometry? For(string? category)
    {
        var name = Icons.GetValueOrDefault(category ?? "", "sliders-horizontal");
        return Application.Current?.TryFindResource("Ic." + name) as Geometry
               ?? Application.Current?.TryFindResource("Ic.sliders-horizontal") as Geometry;
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => For(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
