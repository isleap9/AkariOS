using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Machine.Competitive;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>
/// Competitive Mode (N9, after Akari-Tool's): the card over Optimize › Gaming's games list. Its options (saved in
/// competitive-options.json, the shortcuts read them too), the running session's lines and End session; each game row's
/// Play starts a session (Core's CompetitiveMode on a worker thread), its Desktop shortcut makes
/// <c>AkariOS-Native.exe --competitive "&lt;exe&gt;"</c>. On launch a leftover session (the app closed or crashed
/// during one) asks to put things back; the window closing ends a running one.
/// </summary>
public sealed partial class CompetitiveViewModel(Engine engine, IBackground background, IDialogService dialogs,
    CompetitiveStore? store = null, Func<CompetitiveMode>? mode = null) : ObservableObject
{
    private CompetitiveMode? _mode;
    private bool _loaded;
    private bool _muted;

    public static readonly string[] Priorities = ["High", "Above normal"];

    public CompetitiveStore Store { get; } = store ?? CompetitiveStore.Live();

    /// <summary>Made the first time a session needs it (the real processes, services and power plans).</summary>
    public CompetitiveMode Mode => _mode ??= Made();

    private CompetitiveMode Made()
    {
        var m = mode?.Invoke() ?? new CompetitiveMode(Store,
            CompetitiveSystem.Live(engine.Registry, engine.Services.Services ?? throw new InvalidOperationException("no service manager"),
                engine.Services.PowerCfg ?? throw new InvalidOperationException("no powercfg")), engine.Log);
        m.Status += line => background.Post(() => Say(line));
        return m;
    }

    public IReadOnlyList<string> PriorityItems => Priorities;

    /// <summary>The game of this window's running session, else null (the closing question).</summary>
    public string? ActiveGame => _mode?.Active?.Name;

    [ObservableProperty] public partial int PriorityIndex { get; set; }
    [ObservableProperty] public partial bool GameFocus { get; set; } = true;
    [ObservableProperty] public partial bool PauseServices { get; set; } = true;
    [ObservableProperty] public partial bool PowerPlan { get; set; } = true;
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial bool IsIdle { get; private set; } = true;
    [ObservableProperty] public partial string StatusLine { get; private set; } = "";
    [ObservableProperty] public partial bool HasStatus { get; private set; }
    [ObservableProperty] public partial string Notes { get; private set; } = "";
    [ObservableProperty] public partial bool HasNotes { get; private set; }

    partial void OnPriorityIndexChanged(int value) => SaveOptions();
    partial void OnGameFocusChanged(bool value) => SaveOptions();
    partial void OnPauseServicesChanged(bool value) => SaveOptions();
    partial void OnPowerPlanChanged(bool value) => SaveOptions();

    public CompetitiveOptions Options => new()
    {
        Priority = PriorityIndex == 1 ? CompetitivePriority.AboveNormal : CompetitivePriority.High,
        GameFocus = GameFocus, PauseServices = PauseServices, PowerPlan = PowerPlan,
    };

    /// <summary>The saved options, the first time the page shows.</summary>
    public void Show()
    {
        if (_loaded) return;
        _loaded = true;
        var o = Store.Options();
        _muted = true;
        try
        {
            PriorityIndex = o.Priority == CompetitivePriority.AboveNormal ? 1 : 0;
            (GameFocus, PauseServices, PowerPlan) = (o.GameFocus, o.PauseServices, o.PowerPlan);
        }
        finally { _muted = false; }
    }

    private void SaveOptions()
    {
        if (_muted || !_loaded) return;
        try { Store.SaveOptions(Options); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { engine.Log.WriteFile($"Error: Competitive Mode's options not saved: {e.Message}"); }
    }

    private void Say(string line) => (StatusLine, HasStatus) = (line, line.Length > 0);

    private void Running(bool on) => (IsRunning, IsIdle) = (on, !on);

    /// <summary>The game a row stands for.</summary>
    public static CompetitiveGame GameOf(GameInfo g) => new(g.Exe, g.Name, g.Source == "Steam" ? g.AppId : "");

    /// <summary>Play: one session, its lines on the card; the result and any notes after.</summary>
    public async Task PlayAsync(GameInfo game)
    {
        if (IsRunning) return;
        Running(true);
        (Notes, HasNotes) = ("", false);
        Say($"Starting Competitive Mode for {game.Name}…");
        var options = Options;
        try
        {
            var result = await Task.Run(() => Mode.RunAsync(GameOf(game), options));
            Say(result.Message);
            if (result.Notes.Count > 0) (Notes, HasNotes) = (string.Join(Environment.NewLine, result.Notes), true);
        }
        catch (Exception e)
        {
            Say(e.Message);
            engine.Log.WriteFile($"Error: Competitive Mode: {e}");
        }
        finally { Running(false); }
    }

    /// <summary>End session: what it changed is put back now (the running Play returns).</summary>
    [RelayCommand]
    public Task EndAsync()
    {
        Say("Ending the session…");
        return Task.Run(() => _mode?.End());
    }

    /// <summary>The shortcut's file name: the game's name, less what a file name can't hold.</summary>
    public static string ShortcutName(string game)
    {
        var bad = Path.GetInvalidFileNameChars();
        var name = new string([.. game.Where(c => !bad.Contains(c))]).Trim();
        return $"{(name.Length > 0 ? name : "Game")} (Competitive Mode).lnk";
    }

    public static string ShortcutArguments(string exe) => $"--competitive \"{exe}\"";

    /// <summary>A desktop shortcut that runs the game in Competitive Mode, windowless, with the saved options.</summary>
    public async Task ShortcutAsync(GameInfo game)
    {
        try
        {
            var desktop = UserFolders.Get(engine.Registry, "Desktop") is { Length: > 0 } d ? d : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException("AkariOS's own path is unknown");
            var link = Path.Combine(desktop, ShortcutName(game.Name));
            (engine.Services.Shortcuts ?? throw new InvalidOperationException("no shortcuts")).Create(link, exe, Path.GetDirectoryName(exe), ShortcutArguments(game.Exe), game.Exe);
            engine.Log.Write($"Competitive Mode shortcut: {link}");
            Say($"Shortcut on the desktop: {Path.GetFileNameWithoutExtension(link)}");
        }
        catch (Exception e)
        {
            engine.Log.WriteFile($"Error: Competitive Mode shortcut: {e}");
            await dialogs.ShowErrorAsync("Shortcut not made", e.Message);
        }
    }

    /// <summary>What a leftover session still has changed, one line each.</summary>
    public static IReadOnlyList<string> LeftoverLines(CompetitiveState s)
    {
        var lines = new List<string>();
        if (s.Suspended.Count > 0) lines.Add($"- Suspended: {string.Join(", ", s.Suspended.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase))}");
        if (s.Services.Count > 0) lines.Add($"- Paused: {string.Join(", ", s.Services.Select(p => p.Name))}");
        if (s.PreviousPlan is not null) lines.Add("- The power plan");
        return lines;
    }

    /// <summary>On launch: a session whose AkariOS closed during it asks to put things back.</summary>
    public void CheckLeftover() => background.Run(() =>
    {
        try { return Mode.Leftover(); }
        catch (Exception e)
        {
            engine.Log.WriteFile($"Error: Competitive Mode's leftover check: {e.Message}");
            return null;
        }
    }, r =>
    {
        if (r is CompetitiveState s) _ = AskLeftoverAsync(s);
    });

    private async Task AskLeftoverAsync(CompetitiveState s)
    {
        var lines = LeftoverLines(s);
        var what = lines.Count > 0 ? $"{Environment.NewLine}{string.Join(Environment.NewLine, lines)}" : "";
        if (!await dialogs.ConfirmAsync("Competitive Mode didn't finish",
                $"AkariOS closed while {s.Name} ran in Competitive Mode, so what the session changed is still changed:{what}{Environment.NewLine}{Environment.NewLine}Put it back now?",
                "Put back", "Not now"))
            return;
        background.Run(() => Mode.PutBack(s), n =>
        {
            var notes = n as IReadOnlyList<string> ?? [];
            Say(notes.Count == 0 ? "Competitive Mode: everything is put back" : "Competitive Mode: put back, with notes (akari.log)");
            foreach (var note in notes) engine.Log.WriteFile($"Competitive Mode: {note}");
        });
    }

    /// <summary>The window closing: a running session's changes put back first.</summary>
    public void Shutdown()
    {
        try { _mode?.End(); }
        catch (Exception e) { engine.Log.WriteFile($"Error: Competitive Mode at closing: {e.Message}"); }
    }
}
