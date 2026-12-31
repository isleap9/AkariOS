using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Machine;

namespace AkariOS.App.Tests;

/// <summary>
/// Install AkariOS in the window (InstallRunViewModel): One-click runs its preset in the install screen instead of a
/// console, a normal-mode phase resumes in the window after a restart, a Safe Mode phase in the console, and the
/// screen ends on Done, Stopped in Safe Mode or an error.
/// </summary>
public sealed class InstallRunTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class Nav(List<string> opened) : IShellNavigator
    {
        public void Open(string key) => opened.Add(key);
    }

    private static Core.Tests.FixtureFiles FlatPreset() => AppHarness.Fixtures().Add("src/Presets/AkariOS.json",
        """{ "Name": "AkariOS", "Description": "The setup", "Tweaks": [ "fix-plain", "fix-dark" ] }""");

    private static Core.Tests.FixtureFiles PhasedPreset() => AppHarness.Fixtures().Add("src/Presets/AkariOS.json",
        """{ "Name": "AkariOS", "Phases": [ { "Name": "Preparation", "Tweaks": [ "fix-plain" ] }, { "Name": "Safe Mode: security", "Boot": "SafeMode", "Tweaks": [] }, { "Name": "Debloat and tweaks", "Tweaks": [ "fix-dark" ] } ] }""");

    private static InstallRunViewModel Fresh(AppTest t, out List<double> splashes, List<string>? navigated = null)
    {
        var events = new List<double>();
        var vm = new InstallRunViewModel(t.Engine, t.Work, t.Dialogs, t.Shell, t.Timers, new Nav(navigated ?? []),
            new ResumeEngine(_ => t.Engine), t.Stats, t.Catalogue);
        vm.Splash += events.Add;
        splashes = events;
        return vm;
    }

    [Fact]
    public void Starting_a_preset_runs_it_in_the_window_to_done()
    {
        var t = _h.Make(FlatPreset());
        var vm = t.InstallRun;
        var splashes = new List<double>();
        vm.Splash += splashes.Add;

        vm.Start(t.Engine.Presets.Find("AkariOS")!);

        Assert.True(vm.IsActive);
        Assert.True(vm.IsFinished);
        Assert.Equal(InstallRunState.Done, vm.State);
        Assert.Equal("INSTALLING AKARIOS", vm.Overline);
        Assert.Equal("AkariOS is ready", vm.Heading);
        Assert.Equal(100, vm.GaugePercent);
        Assert.Equal("100%", vm.GaugeText);
        Assert.Equal("installed", vm.GaugeCaption);
        Assert.Equal(2, vm.AppliedCount);
        Assert.Equal(2, vm.Recent.Count);
        Assert.Contains("2 applied", vm.Lead);
        Assert.Equal("Done", Assert.Single(vm.Phases).State);
        Assert.False(t.Shell.Locked);
        Assert.Equal([2.0], splashes);
        Assert.DoesNotContain(t.Toasts, x => x.Contains("Press Enter", StringComparison.OrdinalIgnoreCase));

        vm.DoneCommand.Execute(null);
        Assert.False(vm.IsActive);
        Assert.Contains("Home", t.Navigated);
    }

    [Fact]
    public void A_phased_run_counts_down_the_restart_and_resumes_in_the_window_after_safe_mode()
    {
        var t = _h.Make(PhasedPreset());
        var vm = t.InstallRun;
        var splashes = new List<double>();
        vm.Splash += splashes.Add;
        vm.Start(t.Engine.Presets.Find("AkariOS")!);

        // phase 1 done, then the PC restarts into Safe Mode
        Assert.True(vm.IsRestarting);
        Assert.Equal("Restarting into Safe Mode", vm.Heading);
        Assert.Contains("Safe Mode: security", vm.Lead);
        Assert.Equal((5, 100, "5"), (vm.RestartingIn, vm.GaugePercent, vm.GaugeText));
        Assert.Equal("seconds", vm.GaugeCaption);
        Assert.Equal(1, vm.AppliedCount);
        Assert.Equal("Done", vm.Phases[0].State);
        Assert.Equal("Current", vm.Phases[1].State);
        Assert.Equal("Waiting", vm.Phases[2].State);
        Assert.Equal([("SafeMode", true)], t.Boot.Nexts);
        var saved = t.Runs.Get()!;
        Assert.True(saved.Window);
        Assert.Equal(1, saved.Next);
        Assert.True(t.Shell.Locked);
        Assert.Equal([1.0], splashes); // the phase's splash only, not the end's yet

        // the countdown drains the liquid, one second at a time
        t.Timers.Tick();
        Assert.Equal((4, 80, "4"), (vm.RestartingIn, vm.GaugePercent, vm.GaugeText));
        for (var i = 0; i < 4; i++) t.Timers.Tick();
        Assert.Equal((0, 0, "restarting"), (vm.RestartingIn, vm.GaugePercent, vm.GaugeCaption));

        // in Safe Mode the console (--resume) runs that phase, then sets up a normal-mode restart for the window
        t.SetSafeMode(true);
        var console = new StringWriter();
        Assert.Equal(0, new RunConsole(console, new StringReader("\n"), new QuietConsole()).Resume(t.Runs.Get, _ => t.Engine));
        Assert.Contains("continuing in Safe Mode", console.ToString());
        Assert.Equal(("Normal", true), t.Boot.Nexts[^1]);
        Assert.Equal(2, t.Runs.Get()!.Next);
        Assert.NotNull(t.Runs.Get());

        // back in normal mode: --resume-window opens the window and the install goes on to Done
        t.SetSafeMode(false);
        var navigated = new List<string>();
        var resumed = Fresh(t, out var more, navigated);
        resumed.ResumeIfSaved();
        Assert.Equal(InstallRunState.Done, resumed.State);
        Assert.True(resumed.IsFinished);
        Assert.Equal("AkariOS is ready", resumed.Heading);
        Assert.Equal(2, resumed.AppliedCount);
        Assert.Equal(100, resumed.GaugePercent);
        Assert.All(resumed.Phases, p => Assert.Equal("Done", p.State));
        Assert.Equal([1.0, 2.0], more); // the resumed phase, then the end
        Assert.Null(t.Runs.Get());
        Assert.False(t.Shell.Locked);
        Assert.NotNull(t.Fix("Dark"));

        resumed.DoneCommand.Execute(null);
        Assert.Equal(["Home"], navigated);
    }

    [Fact]
    public void Resuming_with_nothing_saved_says_so_and_shows_nothing()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var vm = t.InstallRun;
        vm.ResumeIfSaved();
        Assert.False(vm.IsActive);
        Assert.Empty(t.Toasts);

        vm.ResumeIfSaved(requested: true);
        Assert.False(vm.IsActive);
        Assert.Contains(t.Toasts, x => x.Contains("nothing to continue"));
    }

    [Fact]
    public void A_run_saved_by_the_console_is_never_resumed_in_the_window()
    {
        var t = _h.Make(FlatPreset());
        var e = t.Engine;
        var made = Core.Runs.PresetRuns.Make(e.Presets.Find("AkariOS")!, e.Loaded, e.Services.Apps, revert: false, sid: "");
        t.Runs.Save(made.Run); // Window = false (CLI presets, the PowerShell app)
        var vm = t.InstallRun;
        vm.ResumeIfSaved();
        Assert.False(vm.IsActive);
        Assert.NotNull(t.Runs.Get());
    }

    [Fact]
    public async Task A_failure_in_safe_mode_stops_and_offers_a_restart()
    {
        var files = AppHarness.Fixtures()
            .AddTweaks(Core.Tests.FixtureTweaks.Create("fix-code", name: "Code", category: "Test", description: "x",
                blocks: ["Apply"], source: "src/Tweaks/Optimize/Test/Code.ps1"))
            .Add("src/Presets/AkariOS.json", """{ "Name": "AkariOS", "Phases": [ { "Name": "Safe", "Boot": "SafeMode", "Tweaks": [ "fix-code" ] } ] }""");
        var t = _h.Make(files, safeMode: true);
        var vm = t.InstallRun;
        vm.Start(t.Engine.Presets.Find("AkariOS")!);

        Assert.Equal(InstallRunState.Stopped, vm.State);
        Assert.Equal("Stopped in Safe Mode", vm.Heading);
        Assert.Equal(1, vm.FailedCount);
        var failure = Assert.Single(vm.Failures);
        Assert.Equal("Code", failure.Name);
        Assert.Contains("only the PowerShell app", failure.Message);
        Assert.True(vm.ShowRestart);
        Assert.Equal("Restart Windows", vm.RestartText);
        Assert.True(vm.ShowDismiss);
        Assert.False(t.Shell.Locked);
        Assert.Null(t.Runs.Get());
        Assert.Contains("safeboot False", t.Boot.Steps);

        t.Dialogs.Answers.Enqueue("Restart now");
        await vm.RestartNowCommand.ExecuteAsync(null);
        Assert.Equal(1, t.Shutdown.Restarts);
    }

    [Fact]
    public async Task Closing_is_refused_while_the_install_runs_and_allowed_when_it_is_done()
    {
        var t = _h.Make(FlatPreset());
        var vm = t.InstallRun;
        t.Work.Hold = true;
        vm.Start(t.Engine.Presets.Find("AkariOS")!);
        Assert.True(vm.IsRunning);
        Assert.True(t.Shell.Locked);
        var guard = new ClosingGuard(t.Shell, t.Downloads, t.Catalogue, t.Dialogs, installRun: vm);
        Assert.False(await guard.CanCloseAsync());
        Assert.Contains("Wait until the install finishes", t.Dialogs.Asked[^1]);

        t.Work.Release();
        Assert.True(vm.IsFinished);
        Assert.False(vm.IsRunning);
        Assert.False(t.Shell.Locked);
        Assert.True(await guard.CanCloseAsync());
    }

    [Fact]
    public async Task One_click_no_longer_starts_while_a_window_run_holds_the_shell()
    {
        var t = _h.Make(FlatPreset());
        t.Shell.Locked = true;
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Contains("Wait until the changes running now are done", t.Dialogs.Asked[^1]);
        Assert.Empty(t.OneClicks);
    }
}
