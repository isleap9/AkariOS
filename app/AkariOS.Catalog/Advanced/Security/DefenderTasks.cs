using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Advanced.Security;

/// <summary>Defender's scheduled tasks, shared with DefenderSettings (its Prepare, normal mode: Task Scheduler doesn't run
/// in Safe Mode): off on Apply, on on Revert.</summary>
public static class DefenderTasks
{
    private static readonly (string Folder, string Name)[] TaskList =
    [
        (@"\Microsoft\Windows\ExploitGuard\", "ExploitGuard MDM policy Refresh"),
        (@"\Microsoft\Windows\Windows Defender\", "Windows Defender Cache Maintenance"),
        (@"\Microsoft\Windows\Windows Defender\", "Windows Defender Cleanup"),
        (@"\Microsoft\Windows\Windows Defender\", "Windows Defender Scheduled Scan"),
        (@"\Microsoft\Windows\Windows Defender\", "Windows Defender Verification"),
    ];

    /// <summary>The (folder, name) pairs.</summary>
    public static IReadOnlyList<(string Folder, string Name)> Tasks(Tweak t) => TaskList;

    public static void SetEnabled(TweakContext c, TweakMode mode)
    {
        var scheduler = FileData.Need(c.Services.Tasks, "Task Scheduler");
        foreach (var (folder, name) in TaskList)
            foreach (var task in scheduler.Find(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)).Where(t => SameFolder(t.Folder, folder)))
                scheduler.SetEnabled(task, mode != TweakMode.Apply);
    }

    // "\Microsoft\Windows\Windows Defender\" as Get-ScheduledTask -TaskPath writes it, "\Microsoft\Windows\Windows
    // Defender" as the Task Scheduler's folder path is
    private static bool SameFolder(string a, string b) => a.TrimEnd('\\').Equals(b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
