using AkariOS.Core.Machine.Competitive;

namespace AkariOS.Core.Tests;

/// <summary>
/// Competitive Mode (N9): a whole session on fakes (processes, services, power plans, Steam) and a fake clock, the
/// record in a temp folder. No real program, service or plan is touched.
/// </summary>
public sealed class CompetitiveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-competitive-{Guid.NewGuid():N}");
    private readonly CompetitiveStore _store;
    private readonly Fake _sys = new();
    private readonly Lines _log = new();

    public CompetitiveTests()
    {
        Directory.CreateDirectory(_dir);
        _store = new CompetitiveStore(Path.Combine(_dir, "competitive.json"), Path.Combine(_dir, "competitive-options.json"));
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private static CancellationToken Ct => CancellationToken.None;

    private const string Exe = @"C:\Games\Zeta\zeta.exe";
    private static readonly CompetitiveGame Game = new(Exe, "Zeta");

    private CompetitiveMode Mode() => new(_store, new CompetitiveSystem(_sys, _sys, _sys, _sys), _log, _sys.Delay, () => _sys.Now);

    private sealed class Lines : IAkariLog
    {
        public List<string> All { get; } = [];

        public void Write(string message) => All.Add(message);

        public void WriteFile(string message) => All.Add(message);
    }

    /// <summary>Processes, services, plans and Steam in memory; Delay moves the clock and runs <see cref="Tick"/>.</summary>
    private sealed class Fake : IProcessControl, IServiceControl, IPowerPlans, ISteam
    {
        public DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        public Action? Tick;
        public List<ProcessEntry> Procs = [new(100, "AkariOS-Native", 1)];
        public List<string> Calls = [];
        public HashSet<string> Refuse = [];
        public Dictionary<string, (string StartType, bool Running)> Services = new() { ["WSearch"] = ("AutomaticDelayed", true), ["SysMain"] = ("Automatic", true) };
        public List<string> Plans = [CompetitiveLists.HighPlan, "381b4222-f694-41f0-9685-ff5bb260df2e"];
        public string? ActivePlan = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public bool SteamRunning;
        public bool SteamInstalled = true;
        public Action<string>? Started;

        public Task Delay(TimeSpan t, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            Now += t;
            Tick?.Invoke();
            return Task.CompletedTask;
        }

        private void Call(string what)
        {
            Calls.Add(what);
            if (Refuse.Any(what.StartsWith)) throw new InvalidOperationException("Access is denied");
        }

        public ProcessEntry Own => Procs[0];

        public IReadOnlyList<ProcessEntry> List() => [.. Procs];

        public void Suspend(int id) => Call($"suspend {id}");

        public void Resume(int id) => Call($"resume {id}");

        public void SetPriority(int id, CompetitivePriority priority) => Call($"priority {id} {priority}");

        public void SetHighIo(int id) => Call($"io {id}");

        public void NoThrottling(int id) => Call($"throttling {id}");

        public void Start(string exe)
        {
            Call($"start {exe}");
            Started?.Invoke(exe);
        }

        public (string StartType, bool Running)? Read(string name) => Services.TryGetValue(name, out var s) ? s : null;

        public void SetStart(string name, string startType)
        {
            Call($"start type {name} {startType}");
            Services[name] = (startType, Services[name].Running);
        }

        public bool Stop(string name)
        {
            Call($"stop {name}");
            Services[name] = (Services[name].StartType, false);
            return true;
        }

        bool IServiceControl.Start(string name)
        {
            Call($"start {name}");
            Services[name] = (Services[name].StartType, true);
            return true;
        }

        public string? Active() => ActivePlan;

        public IReadOnlyList<string> All() => Plans;

        public void Activate(string plan)
        {
            Call($"plan {plan}");
            ActivePlan = plan;
        }

        public bool Running() => SteamRunning;

        public bool Launch(string appId)
        {
            if (!SteamInstalled) return false;
            Call($"steam {appId}");
            return true;
        }
    }

    // the game appears this long after its start and runs this long
    private void GameRuns(TimeSpan after, TimeSpan runs, int id = 500)
    {
        DateTime? from = null;
        _sys.Started = _ => from = _sys.Now;
        _sys.Tick = () =>
        {
            if (from is not { } f) return;
            var on = _sys.Now >= f + after && _sys.Now < f + after + runs;
            _sys.Procs.RemoveAll(p => p.Id == id);
            if (on) _sys.Procs.Add(new(id, "zeta", 1));
        };
    }

    [Fact]
    public async Task A_session_tunes_the_game_and_puts_everything_back_once_it_has_been_gone_30_seconds()
    {
        _sys.Procs.AddRange([new(201, "chrome", 1), new(202, "Discord", 1), new(203, "chrome", 0), new(204, "steam", 1), new(205, "notepad", 1)]);
        GameRuns(TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(10));
        var mode = Mode();
        var result = await mode.RunAsync(Game, new CompetitiveOptions(), Ct);

        Assert.Equal(CompetitiveEnd.Ended, result.Kind);
        Assert.Empty(result.Notes);
        Assert.Equal([
            $"plan {CompetitiveLists.HighPlan}",
            "suspend 201", "suspend 202",
            "start type WSearch Disabled", "stop WSearch", "start type SysMain Disabled", "stop SysMain",
            $"start {Exe}",
            "priority 500 High", "io 500", "throttling 500",
            "resume 201", "resume 202",
            "start type SysMain Automatic", "start SysMain", "start type WSearch AutomaticDelayed", "start WSearch",
            "plan 381b4222-f694-41f0-9685-ff5bb260df2e",
        ], _sys.Calls);
        Assert.Null(_store.Get());
        Assert.Null(mode.Active);
    }

    [Fact]
    public async Task Each_change_is_written_to_the_record_before_it_is_made()
    {
        _sys.Procs.Add(new(201, "chrome", 1));
        // the record as it stands when each call is made; the game's start fails, so all is put back at once
        var seen = new List<string>();
        _sys.Refuse.Add("start C:");
        var r = await new CompetitiveMode(_store, new CompetitiveSystem(new Recording(_sys, () => _store.Get(), seen), _sys, new RecordingPlans(_sys, () => _store.Get(), seen), _sys), _log, _sys.Delay, () => _sys.Now)
            .RunAsync(Game, new CompetitiveOptions(), Ct);
        Assert.Equal(CompetitiveEnd.Failed, r.Kind);
        // the record stays while things are put back (the last line: the plan back), so a crash then is still a leftover
        Assert.Equal(["plan: previous 381b4222-f694-41f0-9685-ff5bb260df2e", "suspend 201: recorded", "plan: previous 381b4222-f694-41f0-9685-ff5bb260df2e"], seen);
        Assert.Null(_store.Get());
        Assert.Contains("resume 201", _sys.Calls);
        Assert.Equal(("AutomaticDelayed", true), _sys.Services["WSearch"]);
    }

    private sealed class Recording(Fake inner, Func<CompetitiveState?> record, List<string> seen) : IProcessControl
    {
        public ProcessEntry Own => inner.Own;

        public IReadOnlyList<ProcessEntry> List() => inner.List();

        public void Suspend(int id)
        {
            seen.Add($"suspend {id}: {(record()?.Suspended.Any(s => s.Id == id) == true ? "recorded" : "not recorded")}");
            inner.Suspend(id);
        }

        public void Resume(int id) => inner.Resume(id);

        public void SetPriority(int id, CompetitivePriority priority) => inner.SetPriority(id, priority);

        public void SetHighIo(int id) => inner.SetHighIo(id);

        public void NoThrottling(int id) => inner.NoThrottling(id);

        public void Start(string exe) => inner.Start(exe);
    }

    private sealed class RecordingPlans(Fake inner, Func<CompetitiveState?> record, List<string> seen) : IPowerPlans
    {
        public string? Active() => inner.Active();

        public IReadOnlyList<string> All() => inner.All();

        public void Activate(string plan)
        {
            if (record() is { } r) seen.Add($"plan: previous {r.PreviousPlan}");
            inner.Activate(plan);
        }
    }

    [Fact]
    public async Task A_game_that_never_starts_puts_everything_back_after_two_minutes()
    {
        var start = _sys.Now;
        var r = await Mode().RunAsync(Game, new CompetitiveOptions(), Ct);
        Assert.Equal(CompetitiveEnd.NotStarted, r.Kind);
        Assert.Equal(TimeSpan.FromSeconds(120), _sys.Now - start);
        Assert.Equal(("AutomaticDelayed", true), _sys.Services["WSearch"]);
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", _sys.ActivePlan);
        Assert.Null(_store.Get());
    }

    [Fact]
    public async Task A_steam_game_starts_through_steam_and_waits_four_minutes_while_steam_starts()
    {
        var start = _sys.Now;
        var r = await Mode().RunAsync(Game with { AppId = "730" }, new CompetitiveOptions { GameFocus = false, PauseServices = false, PowerPlan = false }, Ct);
        Assert.Equal(CompetitiveEnd.NotStarted, r.Kind);
        Assert.Equal(["steam 730"], _sys.Calls);
        Assert.Equal(TimeSpan.FromSeconds(240), _sys.Now - start);

        // Steam already running: two minutes; Steam not installed: the exe
        (_sys.SteamRunning, _sys.Calls) = (true, []);
        start = _sys.Now;
        await Mode().RunAsync(Game with { AppId = "730" }, new CompetitiveOptions { GameFocus = false, PauseServices = false, PowerPlan = false }, Ct);
        Assert.Equal(TimeSpan.FromSeconds(120), _sys.Now - start);
        (_sys.SteamInstalled, _sys.Calls) = (false, []);
        await Mode().RunAsync(Game with { AppId = "730" }, new CompetitiveOptions { GameFocus = false, PauseServices = false, PowerPlan = false }, Ct);
        Assert.Equal([$"start {Exe}"], _sys.Calls);
    }

    [Fact]
    public async Task A_refused_priority_is_a_note_and_the_session_goes_on()
    {
        GameRuns(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(60));
        _sys.Refuse.Add("priority");
        var r = await Mode().RunAsync(Game, new CompetitiveOptions { Priority = CompetitivePriority.AboveNormal }, Ct);
        Assert.Equal(CompetitiveEnd.Ended, r.Kind);
        Assert.Contains(_sys.Calls, c => c == "priority 500 AboveNormal");
        // Above normal leaves the I/O priority alone
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("io", StringComparison.Ordinal));
        Assert.Contains("throttling 500", _sys.Calls);
        Assert.Single(r.Notes);
        Assert.Contains("Above normal priority refused", r.Notes[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_record_whose_app_is_gone_is_a_leftover_and_put_back()
    {
        _sys.Procs.Add(new(201, "chrome", 1));
        _sys.Services["SysMain"] = ("Disabled", false);
        _sys.ActivePlan = CompetitiveLists.HighPlan;
        var left = new CompetitiveState
        {
            Name = "Zeta", OwnerId = 999, OwnerName = "AkariOS-Native", PreviousPlan = "381b4222-f694-41f0-9685-ff5bb260df2e",
            Suspended = [new(201, "chrome"), new(202, "Discord")],
            Services = [new("SysMain", "Automatic", true)],
        };
        _store.Save(left);
        var mode = Mode();
        Assert.False(mode.OtherRunning());
        var found = mode.Leftover();
        Assert.NotNull(found);
        Assert.Empty(mode.PutBack(found));
        // 202 is gone: only 201 is resumed
        Assert.Equal(["resume 201", "start type SysMain Automatic", "start SysMain", "plan 381b4222-f694-41f0-9685-ff5bb260df2e"], _sys.Calls);
        Assert.Null(_store.Get());

        // its app still running it: not a leftover, another session
        _store.Save(new CompetitiveState { Name = "Zeta", OwnerId = 100, OwnerName = "AkariOS-Native" });
        Assert.Null(mode.Leftover());
        Assert.True(mode.OtherRunning());
        await Assert.ThrowsAsync<InvalidOperationException>(() => mode.RunAsync(Game, new CompetitiveOptions(), Ct));
    }

    [Fact]
    public async Task End_puts_everything_back_once_and_the_session_returns()
    {
        GameRuns(TimeSpan.FromSeconds(2), TimeSpan.FromHours(1));
        _sys.Procs.Add(new(201, "chrome", 1));
        var mode = Mode();
        var ticks = 0;
        _sys.Tick += () =>
        {
            if (++ticks == 10) mode.End();
        };
        var r = await mode.RunAsync(Game, new CompetitiveOptions(), Ct);
        Assert.Equal(CompetitiveEnd.Ended, r.Kind);
        Assert.StartsWith("Session ended", r.Message, StringComparison.Ordinal);
        Assert.Single(_sys.Calls, c => c == "resume 201");
        Assert.Single(_sys.Calls, c => c == "plan 381b4222-f694-41f0-9685-ff5bb260df2e");
        Assert.Null(_store.Get());
    }

    [Fact]
    public void The_plan_is_the_first_performance_one_this_pc_has_and_none_when_one_is_active()
    {
        const string balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        Assert.Equal(CompetitiveLists.AkariPlan, CompetitiveLists.PickPlan([balanced, CompetitiveLists.HighPlan, CompetitiveLists.AkariPlan], balanced));
        Assert.Equal(CompetitiveLists.UltimatePlan, CompetitiveLists.PickPlan([CompetitiveLists.HighPlan, CompetitiveLists.UltimatePlan.ToUpperInvariant()], balanced));
        Assert.Null(CompetitiveLists.PickPlan([balanced, CompetitiveLists.HighPlan], CompetitiveLists.HighPlan));
        Assert.Null(CompetitiveLists.PickPlan([balanced], balanced));
        Assert.Equal(["381b4222-f694-41f0-9685-ff5bb260df2e"],
            PowerPlans.Guids(["Power Scheme GUID: 381B4222-F694-41F0-9685-FF5BB260DF2E  (Balanced) *", "Existing Power Schemes (* Active)"]));
    }

    [Fact]
    public void Game_focus_suspends_only_the_listed_apps_in_the_users_session_never_launchers_or_the_game()
    {
        const int own = 100, session = 1;
        Assert.True(CompetitiveLists.Suspends(new(1, "Chrome", 1), "zeta", own, session));
        Assert.False(CompetitiveLists.Suspends(new(1, "chrome", 0), "zeta", own, session));
        Assert.False(CompetitiveLists.Suspends(new(1, "chrome", 1), "chrome", own, session));
        Assert.False(CompetitiveLists.Suspends(new(own, "chrome", 1), "zeta", own, session));
        Assert.False(CompetitiveLists.Suspends(new(1, "EpicGamesLauncher", 1), "zeta", own, session));
        Assert.False(CompetitiveLists.Suspends(new(1, "notepad", 1), "zeta", own, session));
        Assert.DoesNotContain(CompetitiveLists.Suspendable, CompetitiveLists.Never.Contains);
    }

    [Fact]
    public void Options_are_saved_and_read_back()
    {
        Assert.Equal(new CompetitiveOptions(), _store.Options());
        var o = new CompetitiveOptions { Priority = CompetitivePriority.AboveNormal, GameFocus = false };
        _store.SaveOptions(o);
        Assert.Equal(o, _store.Options());
        Assert.Contains("\"AboveNormal\"", File.ReadAllText(Path.Combine(_dir, "competitive-options.json")), StringComparison.Ordinal);
    }
}
