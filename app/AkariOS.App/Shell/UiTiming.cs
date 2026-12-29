using System.Diagnostics;
using System.Windows.Threading;
using AkariOS.Core;

namespace AkariOS.App.Shell;

/// <summary>
/// A debug run's launch times (UI\Motion.ps1): with AKARI_UI_TIMING set, akari.log gets "UI timing: window activated
/// ... ms after the process started" and, at the UI thread's first idle moment (Home drawn), "first page shown".
/// </summary>
public static class UiTiming
{
    public static bool On => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AKARI_UI_TIMING"));

    /// <summary>The line for one moment (pure).</summary>
    public static string Line(string what, double ms) => $"UI timing: {what} {ms:N0} ms after the process started";

    private static double SinceStart()
    {
        try { return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds; }
        catch (Exception) { return 0; }
    }

    public static void Launched(IAkariLog log, Dispatcher dispatcher)
    {
        if (!On) return;
        log.WriteFile(Line("window activated", SinceStart()));
        dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => log.WriteFile(Line("first page shown", SinceStart()))));
    }
}
