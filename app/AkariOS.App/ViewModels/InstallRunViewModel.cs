using System.Collections.ObjectModel;
using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Presets;
using AkariOS.Core.Runs;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>The install screen's step (InstallRunViewModel).</summary>
public enum InstallRunState { Idle, Preparing, Working, Restarting, Done, Stopped, Failed }

/// <summary>One of the screen's recent changes: the Tweak's name and what happened to it.</summary>
public sealed record InstallOutcomeItem(string Name, OutcomeKind Kind)
{
    public string KindText => Kind.ToString();
}

/// <summary>A phase on the screen's strip: its number, name, change count, state ("Done" / "Current" / "Waiting") and
/// whether it runs in Safe Mode.</summary>
public sealed record InstallPhaseItem(int Number, string Name, int Count, string State, bool SafeMode)
{
    public string NumberText => $"{Number}";
    public bool IsDone => State == "Done";
    public bool IsCurrent => State == "Current";
    public string Detail => $"{Count} change{(Count == 1 ? "" : "s")}{(SafeMode ? " · Safe Mode" : "")}";
}

/// <summary>One failed change on the result screen.</summary>
public sealed record InstallFailureItem(string Name, string Message);

/// <summary>Makes the engine a resumed window Run runs on: one for the Run's user (its HKCU), as the console resume does.</summary>
public sealed class ResumeEngine(Func<string, Engine> make)
{
    public Engine For(string sid) => make(sid);
}

/// <summary>
/// Install AkariOS in the window (One-click Standard and Lite): the preset's Run in phases runs off the UI thread
/// while the install screen shows an animated liquid gauge filling with the overall progress. A normal-mode phase
/// resumes in this window after a restart (--resume-window); a Safe Mode phase resumes in the console. The screen
/// ends on the result (Done / Stopped in Safe Mode / an error).
/// </summary>
public sealed partial class InstallRunViewModel : ObservableObject
{
    /// <summary>How many recent changes the feed shows.</summary>
    public const int RecentCount = 5;

    /// <summary>The seconds a restart counts down (Start-AkariPhases' 5).</summary>
    public const int RestartSeconds = 5;

    private readonly Engine _engine;
    private readonly IBackground _background;
    private readonly IDialogService _dialogs;
    private readonly ShellState _shell;
    private readonly ITimers _timers;
    private readonly IShellNavigator _navigator;
    private readonly ResumeEngine _resumeEngine;
    private readonly HomeStats? _stats;
    private readonly CatalogueViewModel? _catalogue;

    private IDisposable? _countdown;
    private int _phaseIndex = -1;
    private int _phaseDone;
    private int _phaseTotal;
    private List<(int Count, bool SafeMode)> _phaseCounts = [];

    public InstallRunViewModel(Engine engine, IBackground background, IDialogService dialogs, ShellState shell, ITimers timers,
        IShellNavigator navigator, ResumeEngine resumeEngine, HomeStats? stats = null, CatalogueViewModel? catalogue = null)
    {
        (_engine, _background, _dialogs, _shell, _timers, _navigator, _resumeEngine, _stats, _catalogue) =
            (engine, background, dialogs, shell, timers, navigator, resumeEngine, stats, catalogue);
    }

    /// <summary>A drop into the liquid: 1 for a phase done, 2 for the whole install (the view calls the gauge's Splash).</summary>
    public event Action<double>? Splash;

    // ---- state

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive), nameof(IsWorking), nameof(IsRestarting), nameof(IsFinished), nameof(IsRunning))]
    public partial InstallRunState State { get; private set; } = InstallRunState.Idle;

    /// <summary>The install screen is shown (a Run was started or resumed).</summary>
    public bool IsActive => State != InstallRunState.Idle;

    /// <summary>Changes are being applied now (or the Run is getting ready): the step, bar and feed show.</summary>
    public bool IsWorking => State is InstallRunState.Preparing or InstallRunState.Working;

    /// <summary>The PC is restarting to go on (countdown running).</summary>
    public bool IsRestarting => State == InstallRunState.Restarting;

    /// <summary>The result is shown (done, stopped in Safe Mode or an error).</summary>
    public bool IsFinished => State is InstallRunState.Done or InstallRunState.Stopped or InstallRunState.Failed;

    /// <summary>A Run is going on: the window refuses to close and other work waits (Locked).</summary>
    public bool IsRunning => IsWorking || IsRestarting;

    // ---- what the screen says

    [ObservableProperty]
    public partial string Overline { get; private set; } = "";

    [ObservableProperty]
    public partial string Heading { get; private set; } = "";

    [ObservableProperty]
    public partial string Lead { get; private set; } = "";

    /// <summary>The Tweak / step running now.</summary>
    [ObservableProperty]
    public partial string Step { get; private set; } = "";

    /// <summary>The liquid gauge's level: overall progress; the seconds left while restarting; 100 when done.</summary>
    [ObservableProperty]
    public partial int GaugePercent { get; private set; }

    [ObservableProperty]
    public partial string GaugeText { get; private set; } = "0%";

    [ObservableProperty]
    public partial string GaugeCaption { get; private set; } = "installed";

    /// <summary>The current phase's progress 0-100 (the thin bar under the step).</summary>
    [ObservableProperty]
    public partial int PhasePercent { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhases))]
    public partial IReadOnlyList<InstallPhaseItem> Phases { get; private set; } = [];

    public bool HasPhases => Phases.Count > 0;

    [ObservableProperty]
    public partial int AppliedCount { get; private set; }

    [ObservableProperty]
    public partial int AlreadyCount { get; private set; }

    [ObservableProperty]
    public partial int SkippedCount { get; private set; }

    [ObservableProperty]
    public partial int FailedCount { get; private set; }

    /// <summary>The latest changes, newest first (at most <see cref="RecentCount"/>).</summary>
    public ObservableCollection<InstallOutcomeItem> Recent { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFailures))]
    public partial IReadOnlyList<InstallFailureItem> Failures { get; private set; } = [];

    public bool HasFailures => Failures.Count > 0;

    [ObservableProperty]
    public partial bool ShowRestart { get; private set; }

    [ObservableProperty]
    public partial bool ShowDismiss { get; private set; }

    [ObservableProperty]
    public partial string RestartText { get; private set; } = "Restart now";

    [ObservableProperty]
    public partial string DismissText { get; private set; } = "Open AkariOS";

    /// <summary>The seconds left on the restart countdown (0 when not restarting).</summary>
    [ObservableProperty]
    public partial int RestartingIn { get; private set; }

    /// <summary>run.json holds a window Run waiting to go on (after a restart).</summary>
    public bool HasSavedRun
    {
        get
        {
            try { return _engine.RunStore?.Get() is { Window: true }; }
            catch (Exception) { return false; }
        }
    }

    // ---- starting and resuming

    /// <summary>One-click's hand-off: the preset's Run starts in the window (the restore point was made already).</summary>
    public void Start(Preset preset)
    {
        if (IsActive) return;
        ResetFor(preset.Name);
        Heading = "Getting ready";
        Lead = "Reading the apps, features and settings on this PC...";
        Step = "Getting ready...";
        State = InstallRunState.Preparing;
        _shell.Locked = true;
        _background.Run(() => Prepare(preset), Finished);
    }

    /// <summary>After a restart (or a launch with a saved window Run): the saved Run goes on from its next phase.</summary>
    public void ResumeIfSaved(bool requested = false)
    {
        if (IsActive) return;
        PhaseRun? run = null;
        try { run = _engine.RunStore?.Get(); } catch (Exception) { }
        if (run is not { Window: true })
        {
            if (requested) _shell.Toast("AkariOS", "There is nothing to continue.");
            return;
        }
        ResetFor(run.Name);
        State = InstallRunState.Preparing;
        _shell.Locked = true;
        var phases = run.Phases.ToList();
        var next = Math.Clamp(run.Next, 0, phases.Count);
        _phaseIndex = next;
        _phaseDone = 0;
        _phaseTotal = next < phases.Count ? phases[next].Items.Count : 0;
        _phaseCounts = [.. phases.Select(p => (p.Items.Count, p.Boot == Boot.SafeMode))];
        Phases = PhaseItems(phases, next);
        foreach (var o in run.Outcomes) Count(o.Kind);
        foreach (var o in Enumerable.Reverse(run.Outcomes).Take(RecentCount)) Recent.Add(Item(o));
        var current = next < phases.Count ? phases[next] : null;
        Heading = current?.Name ?? "Continuing";
        Lead = current is null
            ? "Finishing the install..."
            : PhaseLead(next + 1, phases.Count, current);
        Step = "Continuing where it left off...";
        UpdateOverall();
        _background.Run(() => Execute(_resumeEngine.For(run.Sid), run), Finished);
    }

    private object Prepare(Preset preset)
    {
        var e = _engine;
        try
        {
            e.Log.Write("Reading the apps and features on this PC...");
            var made = PresetRuns.Make(preset, e.Loaded, e.Services.Apps, revert: false, e.Services.UserSid ?? "");
            made.Run.Window = true;
            made.Run.RegSkip = [.. OneClickPicks.RegSkip(preset.Skip, made.Tweaks)];
            foreach (var u in made.Unknown) e.Log.WriteFile($"Warning: preset {preset.Name}: '{u}' is not a Tweak here");
            return Execute(e, made.Run);
        }
        catch (Exception error)
        {
            return new RunResult(error);
        }
    }

    private RunResult Execute(Engine e, PhaseRun run)
    {
        try
        {
            var watch = new RunWatcher
            {
                Phase = (index, phases) => _background.Post(() => ShowPhase(index, phases)),
                Each = o => _background.Post(() => ShowOutcome(o)),
                Restarting = notice => _background.Post(() => ShowRestarting(notice)),
            };
            var progress = new PostedProgress(_background, ShowProgress);
            var status = e.Phases(progress, watch).Start(run);
            AkariOS.Core.Runs.Phases.Summary(run.Outcomes, e.Log);
            return new RunResult(status, [.. run.Outcomes]);
        }
        catch (Exception error)
        {
            return new RunResult(error);
        }
    }

    // ---- what the Run reports (sent to the UI thread)

    private void ShowPhase(int index, IReadOnlyList<RunPhase> phases)
    {
        if (State is not (InstallRunState.Preparing or InstallRunState.Working)) return;
        _phaseIndex = index;
        _phaseDone = 0;
        _phaseTotal = index < phases.Count ? phases[index].Items.Count : 0;
        _phaseCounts = [.. phases.Select(p => (p.Items.Count, p.Boot == Boot.SafeMode))];
        Phases = PhaseItems(phases, index);
        PhasePercent = 0;
        if (index >= phases.Count) return;
        var current = phases[index];
        State = InstallRunState.Working;
        Heading = current.Name;
        Lead = PhaseLead(index + 1, phases.Count, current);
        Step = "";
        UpdateOverall();
        if (index > 0) Splash?.Invoke(1);
    }

    private void ShowProgress(RunProgress p)
    {
        if (State is not (InstallRunState.Preparing or InstallRunState.Working)) return;
        _phaseDone = p.Done;
        _phaseTotal = p.Total;
        PhasePercent = p.Total > 0 ? (int)Math.Round(100.0 * Math.Clamp(p.Done, 0, p.Total) / p.Total) : 0;
        Step = p.Step;
        UpdateOverall();
    }

    private void ShowOutcome(Outcome o)
    {
        if (!IsActive || State == InstallRunState.Failed) return;
        Count(o.Kind);
        Recent.Insert(0, Item(o));
        while (Recent.Count > RecentCount) Recent.RemoveAt(Recent.Count - 1);
    }

    private void ShowRestarting(RestartNotice notice)
    {
        if (State is not (InstallRunState.Preparing or InstallRunState.Working)) return;
        State = InstallRunState.Restarting;
        Heading = notice.Title;
        Lead = notice.Detail;
        Step = "";
        PhasePercent = 100;
        if (_phaseIndex >= 0)
        {
            Phases = [.. Phases.Select(p => p.Number - 1 <= _phaseIndex ? p with { State = "Done" }
                : p.Number - 1 == _phaseIndex + 1 ? p with { State = "Current" } : p)];
            Splash?.Invoke(1); // the phase is done
        }
        RestartingIn = RestartSeconds;
        GaugePercent = 100;
        GaugeText = $"{RestartSeconds}";
        GaugeCaption = "seconds";
        _countdown?.Dispose();
        _countdown = _timers.Every(TimeSpan.FromSeconds(1), TickCountdown);
    }

    private void TickCountdown()
    {
        if (State != InstallRunState.Restarting) return;
        RestartingIn = Math.Max(0, RestartingIn - 1);
        GaugePercent = RestartingIn * 100 / RestartSeconds;
        GaugeText = $"{RestartingIn}";
        if (RestartingIn > 0) return;
        GaugeCaption = "restarting";
        _countdown?.Dispose();
        _countdown = null;
    }

    private void Finished(object? result)
    {
        var r = result as RunResult ?? new RunResult(new InvalidOperationException("the install stopped unexpectedly"));
        if (r.Error is { } error)
        {
            StopCountdown();
            _shell.Locked = false;
            _engine.Log.WriteFile($"Error: installing: {error}");
            State = InstallRunState.Failed;
            Heading = "The install stopped";
            Lead = error.Message;
            Step = "";
            ShowRestart = false;
            ShowDismiss = true;
            DismissText = "Close";
            return;
        }
        SyncCounts(r.Outcomes);
        // the restarting screen stands (its countdown goes on to 0); the PC is going down
        if (r.Status == PhasesStatus.Restarting) return;
        StopCountdown();
        _shell.Locked = false;
        Failures = [.. r.Outcomes.Where(o => o.Kind == OutcomeKind.Failed)
            .Select(o => new InstallFailureItem(NameOf(o.Id), o.Message))];
        if (r.Status == PhasesStatus.Stopped)
        {
            State = InstallRunState.Stopped;
            Heading = "Stopped in Safe Mode";
            Lead = "A change failed and Safe Mode is off again. Restart when you are ready.";
            Step = "";
            ShowRestart = true;
            RestartText = "Restart Windows";
            ShowDismiss = true;
            DismissText = "Close";
            return;
        }
        State = InstallRunState.Done;
        Phases = [.. Phases.Select(p => p with { State = "Done" })];
        PhasePercent = 100;
        GaugePercent = 100;
        GaugeText = "100%";
        GaugeCaption = "installed";
        Heading = "AkariOS is ready";
        Lead = SummaryText();
        Step = "";
        ShowRestart = r.Outcomes.Any(o => o.Reboot);
        RestartText = "Restart now";
        ShowDismiss = true;
        DismissText = "Open AkariOS";
        Splash?.Invoke(2);
        _stats?.Stale();
        _catalogue?.NotifyApplied();
    }

    // ---- result actions

    /// <summary>Restart Windows now (the Done screen when a change needs it, or after a Safe Mode stop).</summary>
    [RelayCommand]
    private async Task RestartNowAsync()
    {
        if (_engine.Shutdown is not { } shutdown) return;
        if (!await _dialogs.ConfirmAsync("Restart", "Restart the PC now? Save your work first.", "Restart now", "Cancel")) return;
        _background.Run(() =>
        {
            try { shutdown.Restart(); }
            catch (Exception e) { _engine.Log.WriteFile($"Error: restarting: {e.Message}"); }
            return null;
        }, _ => { });
    }

    /// <summary>Close the result screen: back to Home after an install, or back to the page underneath.</summary>
    [RelayCommand]
    private void Done()
    {
        var installed = State == InstallRunState.Done;
        _countdown?.Dispose();
        _countdown = null;
        State = InstallRunState.Idle;
        _shell.Locked = false;
        if (installed) _navigator.Open("Home");
    }

    // ---- helpers

    private void StopCountdown()
    {
        _countdown?.Dispose();
        _countdown = null;
    }

    private void ResetFor(string name)
    {
        StopCountdown();
        RestartingIn = 0;
        _phaseIndex = -1;
        _phaseDone = _phaseTotal = 0;
        _phaseCounts = [];
        AppliedCount = AlreadyCount = SkippedCount = FailedCount = 0;
        Recent.Clear();
        Failures = [];
        PhasePercent = 0;
        GaugePercent = 0;
        GaugeText = "0%";
        GaugeCaption = "installed";
        Phases = [];
        Overline = name == OneClickPicks.LitePreset ? "INSTALLING AKARIOS LITE" : "INSTALLING AKARIOS";
        Heading = "";
        Lead = "";
        Step = "";
        ShowRestart = ShowDismiss = false;
        RestartText = "Restart now";
        DismissText = "Open AkariOS";
    }

    private void SyncCounts(IReadOnlyList<Outcome> outcomes)
    {
        AppliedCount = outcomes.Count(o => o.Kind is OutcomeKind.Applied or OutcomeKind.Reverted);
        AlreadyCount = outcomes.Count(o => o.Kind == OutcomeKind.Already);
        SkippedCount = outcomes.Count(o => o.Kind == OutcomeKind.Skipped);
        FailedCount = outcomes.Count(o => o.Kind == OutcomeKind.Failed);
    }

    private void Count(OutcomeKind kind)
    {
        switch (kind)
        {
            case OutcomeKind.Applied or OutcomeKind.Reverted: AppliedCount++; break;
            case OutcomeKind.Already: AlreadyCount++; break;
            case OutcomeKind.Skipped: SkippedCount++; break;
            case OutcomeKind.Failed: FailedCount++; break;
        }
    }

    private void UpdateOverall()
    {
        var total = 0;
        var before = 0;
        for (var i = 0; i < _phaseCounts.Count; i++)
        {
            total += _phaseCounts[i].Count;
            if (i < _phaseIndex) before += _phaseCounts[i].Count;
        }
        var done = before + Math.Min(_phaseDone, _phaseTotal);
        GaugePercent = total == 0 ? 0 : Math.Clamp((int)Math.Round(100.0 * Math.Min(done, total) / total), 0, 100);
        GaugeText = $"{GaugePercent}%";
        GaugeCaption = "installed";
    }

    private static IReadOnlyList<InstallPhaseItem> PhaseItems(IReadOnlyList<RunPhase> phases, int current) =>
        [.. phases.Select((p, i) => new InstallPhaseItem(i + 1, p.Name, p.Items.Count,
            i < current ? "Done" : i == current ? "Current" : "Waiting", p.Boot == Boot.SafeMode))];

    private static string PhaseLead(int number, int count, RunPhase phase) =>
        $"Phase {number} of {count}{(phase.Boot == Boot.SafeMode ? " · Safe Mode" : "")} · {phase.Items.Count} change{(phase.Items.Count == 1 ? "" : "s")}";

    private string NameOf(string id)
    {
        try { return _engine.Find(id)?.Name ?? id; }
        catch (Exception) { return id; }
    }

    private InstallOutcomeItem Item(Outcome o) => new(NameOf(o.Id), o.Kind);

    private string SummaryText()
    {
        var parts = new List<string> { $"{AppliedCount} applied" };
        if (AlreadyCount > 0) parts.Add($"{AlreadyCount} already set");
        if (SkippedCount > 0) parts.Add($"{SkippedCount} skipped");
        if (FailedCount > 0) parts.Add($"{FailedCount} failed");
        return string.Join(" · ", parts);
    }

    private sealed class RunResult
    {
        public RunResult(Exception error) => Error = error;

        public RunResult(PhasesStatus status, IReadOnlyList<Outcome> outcomes)
        {
            Status = status;
            Outcomes = outcomes;
        }

        public PhasesStatus Status { get; }
        public IReadOnlyList<Outcome> Outcomes { get; } = [];
        public Exception? Error { get; }
    }
}
