using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Disable-Tasks (its Xbox task is lite-xbox-tasks).</summary>
[TweakCode("lite-tasks")]
public sealed class LiteTasks : ITweakCode
{
    public static readonly IReadOnlyList<(string Folder, string Name)> Tasks =
    [
        (@"\Microsoft\Windows\Application Experience", "Microsoft Compatibility Appraiser"),
        (@"\Microsoft\Windows\Customer Experience Improvement Program", "Consolidator"),
        (@"\Microsoft\Windows\Customer Experience Improvement Program", "UsbCeip"),
        (@"\Microsoft\Windows\Autochk", "Proxy"),
        (@"\Microsoft\Windows\DiskDiagnostic", "Microsoft-Windows-DiskDiagnosticDataCollector"),
        (@"\Microsoft\Windows\Feedback\Siuf", "DmClient"),
        (@"\Microsoft\Windows\Feedback\Siuf", "DmClientOnScenarioDownload"),
        (@"\Microsoft\Windows\Maps", "MapsUpdateTask"),
        (@"\Microsoft\Windows\Maps", "MapsToastTask"),
    ];

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var (folder, name) in Tasks) SetOne(c, folder, name);
    }

    /// <summary>Disables one task when it exists; failures are logged, as the script skips them.</summary>
    public static void SetOne(TweakContext c, string folder, string name)
    {
        var tasks = TweakServices.Need(c.Services.Tasks, "task scheduler");
        var windows = TweakServices.Folder(c.Services.Windows, "Windows");
        var path = folder + "\\";
        try
        {
            if (tasks.One(path, name) is null) return;
            TaskSwitch.Set(tasks, c.Services.Trusted, windows, path, name, false);
        }
        catch (Exception e) { c.Log.Write($"Warning: task {path}{name}: {e.Message}"); }
    }
}
