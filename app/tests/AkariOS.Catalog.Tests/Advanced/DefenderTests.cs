using AkariOS.Catalog.Advanced.Security;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Tests.Advanced;

/// <summary>Advanced > Security > security-defender-settings: its scheduled tasks change in Prepare (normal mode),
/// never in Apply / Revert (Safe Mode has no Task Scheduler).</summary>
public sealed class DefenderTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    [Fact]
    public void Defender_settings_changes_its_scheduled_tasks_in_prepare_not_in_safe_mode()
    {
        var t = _h.Tweak("security-defender-settings");
        Assert.True(t.SafeMode);
        Assert.Contains("Prepare", t.Blocks);
        var tasks = DefenderTasks.Tasks(t)
            .Select(x => new ScheduledTask(Core.Machine.TaskScheduler.FolderOf(x.Folder), x.Name))
            .ToList();
        Assert.Equal(5, tasks.Count);
        foreach (var task in tasks) _h.Tasks.All[task] = true;

        // in Safe Mode Apply / Revert only write the values; Task Scheduler isn't available there
        Assert.Equal(OutcomeKind.Applied, _h.Run(t.Id, TweakMode.Apply).Kind);
        Assert.All(tasks, task => Assert.True(_h.Tasks.All[task]));
        // Windows bumps the firewall notification Epoch itself: not part of the State check
        _h.Set(@"HKLM:\SYSTEM\CurrentControlSet\Services\SharedAccess\Epoch", "Epoch", 1233, "DWord");
        Assert.Equal(TweakState.Optimized, _h.State(t.Id));

        Assert.Equal(OutcomeKind.Reverted, _h.Run(t.Id, TweakMode.Revert).Kind);
        Assert.All(tasks, task => Assert.True(_h.Tasks.All[task]));
        // Smart App Control goes back to Evaluation (2), not Enforce
        Assert.Equal(2u, _h.Get(@"HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy", "VerifiedAndReputablePolicyState"));
        Assert.Equal(TweakState.Default, _h.State(t.Id));

        // Prepare in normal mode, before the restart into Safe Mode
        Assert.Null(_h.Engine.Runner.Prepare(t, TweakMode.Apply));
        Assert.All(tasks, task => Assert.False(_h.Tasks.All[task]));
        Assert.Null(_h.Engine.Runner.Prepare(t, TweakMode.Revert));
        Assert.All(tasks, task => Assert.True(_h.Tasks.All[task]));
    }

    [Fact]
    public void Defender_off_moves_smartscreen_as_trustedinstaller()
    {
        var t = _h.Tweak("security-defender-off");
        var windows = _h.Folder("Windows");
        var system32 = Path.Combine(windows, "System32");
        Directory.CreateDirectory(system32);
        var from = Path.Combine(system32, "smartscreen.exe");
        var to = Path.Combine(windows, "smartscreen.exe");
        File.WriteAllBytes(from, []);

        Assert.Equal(OutcomeKind.Applied, _h.Run(t.Id, TweakMode.Apply).Kind);
        Assert.False(File.Exists(from));
        Assert.True(File.Exists(to));
        Assert.Empty(_h.Trusted.Started);
        Assert.Equal(TweakState.Optimized, _h.State(t.Id));

        Assert.Equal(OutcomeKind.Reverted, _h.Run(t.Id, TweakMode.Revert).Kind);
        Assert.True(File.Exists(from));
        Assert.False(File.Exists(to));
        Assert.Equal(TweakState.Default, _h.State(t.Id));
    }
}
