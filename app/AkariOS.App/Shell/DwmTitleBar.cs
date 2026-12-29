using System.Runtime.InteropServices;

namespace AkariOS.App.Shell;

/// <summary>
/// Windows' own title bar in the app's theme: DWM's immersive dark mode (Windows 10 20H1 and later). Without it the
/// caption stays light while the app is dark.
/// </summary>
internal static partial class DwmTitleBar
{
    private const int UseImmersiveDarkMode = 20;

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    public static void SetDark(nint hwnd, bool dark)
    {
        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, 20, ref value, sizeof(int));
    }

    /// <summary>Windows 11 rounded window corners (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2).</summary>
    public static void SetRoundedCorners(nint hwnd)
    {
        var value = 2;
        _ = DwmSetWindowAttribute(hwnd, 33, ref value, sizeof(int));
    }
}
