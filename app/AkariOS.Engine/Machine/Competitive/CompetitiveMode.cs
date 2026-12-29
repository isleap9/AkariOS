namespace AkariOS.Core.Machine.Competitive;

/// <summary>How a session ended: the game closed (or End session), it never started, or a step failed.</summary>
public enum CompetitiveEnd { Ended, NotStarted, Failed }

public sealed record CompetitiveResult(CompetitiveEnd Kind, string Message, IReadOnlyList<string> Notes);

/// <summary>
/// Competitive Mode (after Akari-Tool's CompetitiveService): a session around one game launch. Before it: a performance
/// plan this PC has made active, browsers, chat and media suspended (Game Focus), Windows Search and SysMain paused.
/// Then the game starts (through Steam when it has an AppID), is waited for, and tuned once it runs: High or Above
/// normal CPU priority, high I/O priority (High only), no power throttling; a refusal (anti-cheat) is a note and the
/// session goes on. When the game has been gone 30 s, or End session is asked, everything is put back. Every change is
/// written to the store first, so a crash leaves a record the next launch offers to put back (Leftover / PutBack). The
/// game not starting in time, or a step failing, puts everything back at once. Every OS call goes through
/// <see cref="CompetitiveSystem"/>; delay and clock are injected (tests run a session in no time).
/// </summary>
public sealed class CompetitiveMode(CompetitiveStore store, CompetitiveSystem system, IAkariLog log,
    Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTime>? now = null)
{
    private readonly object _gate = new();
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);
    private CompetitiveState? _active;
    private CancellationTokenSource? _stop;

    public CompetitiveStore Store => store;

    /// <summary>A progress line (the page's status, akari.log).</summary>
    public event Action<string>? Status;

    /// <summary>This process's session, while one runs.</summary>
    public CompetitiveState? Active
    {
        get { lock (_gate) return _active; }
    }

    /// <summary>The record of a session whose AkariOS process is gone (crashed, or the PC restarted): what it changed
    /// is still changed. Null when there is none, or its process still runs it (a shortcut's session).</summary>
    public CompetitiveState? Leftover()
    {
        if (Active is not null || store.Get() is not { } s) return null;
        return Alive(s) ? null : s;
    }

    /// <summary>The record belongs to a running session of another AkariOS process.</summary>
    public bool OtherRunning() => Active is null && store.Get() is { } s && Alive(s);

    private bool Alive(CompetitiveState s) =>
        system.Processes.List().Any(p => p.Id == s.OwnerId && string.Equals(p.Name, s.OwnerName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Puts a leftover's changes back and removes its record; the notes say what could not be.</summary>
    public IReadOnlyList<string> PutBack(CompetitiveState leftover)
    {
        var notes = new List<string>();
        Say($"Competitive Mode: putting back what the session of {leftover.Name} changed");
        Restore(leftover, notes);
        store.Clear();
        return notes;
    }

    /// <summary>Ends this process's session now (End session; the window closing): what it changed is put back here,
    /// the running session returns as Ended.</summary>
    public void End()
    {
        CompetitiveState? s;
        lock (_gate)
        {
            s = _active;
            _active = null;
            _stop?.Cancel();
        }
        if (s is null) return;
        var notes = new List<string>();
        Restore(s, notes);
        store.Clear();
    }

    /// <summary>One session, from the changes before the game to the ones put back after it.</summary>
    public async Task<CompetitiveResult> RunAsync(CompetitiveGame game, CompetitiveOptions options, CancellationToken cancel = default)
    {
        var own = system.Processes.Own;
        var state = new CompetitiveState
        {
            Game = game.Exe, Name = game.Name, AppId = game.AppId, StartedUtc = _now(), OwnerId = own.Id, OwnerName = own.Name,
        };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        lock (_gate)
        {
            if (_active is not null) throw new InvalidOperationException("A Competitive Mode session is already running");
            if (store.Get() is { } other && Alive(other)) throw new InvalidOperationException($"A Competitive Mode session of {other.Name} is already running");
            (_active, _stop) = (state, stop);
        }
        var notes = new List<string>();
        var (kind, message) = (CompetitiveEnd.Ended, "");
        try
        {
            store.Save(state);
            Say($"Competitive Mode: {game.Name}");
            if (options.PowerPlan) Plan(state);
            if (options.GameFocus) Focus(state, game, notes);
            if (options.PauseServices) Pause(state, notes);

            var running = Pids(game).Count > 0;
            var steamStarting = false;
            if (running) Say($"{game.Name} is already running");
            else
            {
                // a Steam game through Steam (its overlay, cloud saves, DRM); the exe when Steam isn't installed
                var viaSteam = false;
                if (game.AppId.Length > 0)
                {
                    steamStarting = !system.Steam.Running();
                    viaSteam = system.Steam.Launch(game.AppId);
                    steamStarting &= viaSteam;
                }
                if (viaSteam) Say($"Starting {game.Name} through Steam (AppID {game.AppId})");
                else
                {
                    Say($"Starting {game.Name}");
                    system.Processes.Start(game.Exe);
                }
            }

            if (!running && !await Started(game, CompetitiveLists.StartTime(steamStarting), stop.Token))
            {
                (kind, message) = (CompetitiveEnd.NotStarted, $"{game.Name} didn't start in time: everything is put back");
                return Done();
            }
            Say($"{game.Name} is running: tuned, watching for it to close");
            await Watch(game, options, notes, stop.Token);
            message = $"{game.Name} closed: everything is put back";
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            message = "Session ended: everything is put back";
        }
        catch (Exception e)
        {
            (kind, message) = (CompetitiveEnd.Failed, $"Competitive Mode stopped: {e.Message}. Everything is put back");
        }
        return Done();

        CompetitiveResult Done()
        {
            bool mine;
            lock (_gate)
            {
                mine = ReferenceEquals(_active, state);
                if (mine) (_active, _stop) = (null, null);
                else if (ReferenceEquals(_stop, stop)) _stop = null;
            }
            // End() already put it back when it isn't ours any more
            if (mine)
            {
                Restore(state, notes);
                store.Clear();
            }
            Say(message);
            foreach (var n in notes) log.WriteFile($"Competitive Mode: {n}");
            return new CompetitiveResult(kind, message, notes);
        }
    }

    private void Plan(CompetitiveState state)
    {
        var active = system.Plans.Active();
        if (CompetitiveLists.PickPlan(system.Plans.All(), active) is not { } plan) return;
        state.PreviousPlan = active;
        store.Save(state);
        system.Plans.Activate(plan);
        Say("Power plan: a performance plan");
    }

    private void Focus(CompetitiveState state, CompetitiveGame game, List<string> notes)
    {
        var own = system.Processes.Own;
        foreach (var p in system.Processes.List().Where(p => CompetitiveLists.Suspends(p, game.ProcessName, own.Id, own.Session)))
        {
            var s = new SuspendedProcess(p.Id, p.Name);
            state.Suspended.Add(s);
            store.Save(state);
            try { system.Processes.Suspend(p.Id); }
            catch (Exception e)
            {
                state.Suspended.Remove(s);
                store.Save(state);
                notes.Add($"{p.Name} not suspended: {e.Message}");
            }
        }
        if (state.Suspended.Count > 0) Say($"Game Focus: {string.Join(", ", state.Suspended.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase))} suspended");
    }

    private void Pause(CompetitiveState state, List<string> notes)
    {
        foreach (var name in CompetitiveLists.Services)
        {
            if (system.Services.Read(name) is not { } now) continue;
            if (now.StartType == "Disabled" && !now.Running) continue;
            state.Services.Add(new PausedService(name, now.StartType, now.Running));
            store.Save(state);
            try
            {
                // disabled first, so Windows doesn't start it again while the game runs
                if (now.StartType != "Disabled") system.Services.SetStart(name, "Disabled");
                if (now.Running && !system.Services.Stop(name)) notes.Add($"{name} didn't stop");
            }
            catch (Exception e) { notes.Add($"{name} not paused: {e.Message}"); }
        }
        if (state.Services.Count > 0) Say($"Paused: {string.Join(", ", state.Services.Select(s => s.Name))}");
    }

    private List<int> Pids(CompetitiveGame game) =>
        system.Processes.List().Where(p => string.Equals(p.Name, game.ProcessName, StringComparison.OrdinalIgnoreCase)).Select(p => p.Id).ToList();

    private async Task<bool> Started(CompetitiveGame game, TimeSpan time, CancellationToken cancel)
    {
        var until = _now() + time;
        while (_now() < until)
        {
            await _delay(CompetitiveLists.StartPoll, cancel);
            if (Pids(game).Count > 0) return true;
        }
        return false;
    }

    // tunes each of the game's processes once (a game may start more), until it has been gone long enough
    private async Task Watch(CompetitiveGame game, CompetitiveOptions options, List<string> notes, CancellationToken cancel)
    {
        var tuned = new HashSet<int>();
        var seen = _now();
        while (true)
        {
            var pids = Pids(game);
            if (pids.Count > 0) seen = _now();
            else if (_now() - seen >= CompetitiveLists.Gone) return;
            foreach (var id in pids.Where(tuned.Add)) Tune(id, game, options, notes);
            await _delay(CompetitiveLists.WatchPoll, cancel);
        }
    }

    private void Tune(int id, CompetitiveGame game, CompetitiveOptions options, List<string> notes)
    {
        void Try(string what, Action call)
        {
            try { call(); }
            catch (Exception e) { notes.Add($"{game.Name}: {what} refused ({e.Message}; an anti-cheat may protect it)"); }
        }
        Try(options.Priority == CompetitivePriority.High ? "High priority" : "Above normal priority", () => system.Processes.SetPriority(id, options.Priority));
        if (options.Priority == CompetitivePriority.High) Try("high I/O priority", () => system.Processes.SetHighIo(id));
        Try("no power throttling", () => system.Processes.NoThrottling(id));
    }

    // never throws: each thing put back on its own, a failure a note
    private void Restore(CompetitiveState state, List<string> notes)
    {
        void Try(string what, Action call)
        {
            try { call(); }
            catch (Exception e) { notes.Add($"{what}: {e.Message}"); }
        }
        if (state.Suspended.Count > 0)
        {
            var list = new List<ProcessEntry>();
            Try("Reading the programs", () => list = [.. system.Processes.List()]);
            foreach (var s in state.Suspended)
                if (list.Any(p => p.Id == s.Id && string.Equals(p.Name, s.Name, StringComparison.OrdinalIgnoreCase)))
                    Try($"{s.Name} not resumed", () => system.Processes.Resume(s.Id));
        }
        foreach (var s in Enumerable.Reverse(state.Services))
            Try($"{s.Name} not put back", () =>
            {
                if (system.Services.Read(s.Name) is not { } now) return;
                if (now.StartType != s.StartType) system.Services.SetStart(s.Name, s.StartType);
                if (s.WasRunning && !now.Running && !system.Services.Start(s.Name)) notes.Add($"{s.Name} didn't start again");
            });
        if (state.PreviousPlan is { } plan)
            Try("Power plan not put back", () =>
            {
                if (system.Plans.All().Contains(plan, StringComparer.OrdinalIgnoreCase)) system.Plans.Activate(plan);
                else notes.Add("The power plan before the session is gone: the performance plan stays");
            });
    }

    private void Say(string line)
    {
        log.Write(line);
        Status?.Invoke(line);
    }
}
