using System.IO;
using AkariOS.Catalog;
using AkariOS.Core;
using AkariOS.Core.Presets;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;

namespace AkariOS.App;

/// <summary>The console's look: its title, colours, clearing (the real console, or nothing in tests).</summary>
public interface IConsoleLook
{
    void Title(string title);
    void Color(ConsoleColor color);
    void Reset();

    /// <summary>True when the console takes 24-bit colour escapes (virtual terminal sequences).</summary>
    bool Vt { get; }

    /// <summary>The window's width in columns.</summary>
    int Width { get; }

    /// <summary>Widens the window to <paramref name="columns"/> when it fits on screen; best effort.</summary>
    void Widen(int columns);

    /// <summary>This PC's facts for the banner (Fetch.ReadFacts in the real console).</summary>
    FetchFacts Facts();
}

/// <summary>Tests: no title, no colours.</summary>
public sealed class QuietConsole : IConsoleLook
{
    public void Title(string title) { }
    public void Color(ConsoleColor color) { }
    public void Reset() { }
    public bool Vt => false;
    public int Width => 120;
    public void Widen(int columns) { }
    public FetchFacts Facts() => new();
}

/// <summary>The window the console runner opened (AllocConsole): black, grey text.</summary>
public sealed partial class RealConsole : IConsoleLook
{
    [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
    private static partial IntPtr GetStdHandle(int handle);

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(IntPtr console, out uint mode);

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(IntPtr console, uint mode);

    private bool? vt;

    /// <summary>Turns on virtual terminal processing (ENABLE_VIRTUAL_TERMINAL_PROCESSING) the first time it is asked.</summary>
    public bool Vt => vt ??= EnableVt();

    private static bool EnableVt()
    {
        if (Environment.GetEnvironmentVariable("AKARI_CONSOLE_VT") is "0") return false;
        var h = GetStdHandle(-11);
        return GetConsoleMode(h, out var mode) && ((mode & 4) != 0 || SetConsoleMode(h, mode | 4));
    }

    public int Width { get { try { return Console.WindowWidth; } catch (IOException) { return 120; } } }

    public void Widen(int columns)
    {
        try
        {
            if (columns > Console.WindowWidth && columns <= Console.LargestWindowWidth)
            {
                Console.BufferWidth = Math.Max(Console.BufferWidth, columns);
                Console.WindowWidth = columns;
            }
        }
        catch (Exception e) when (e is IOException or ArgumentException or PlatformNotSupportedException) { }
    }

    public FetchFacts Facts() => Fetch.ReadFacts();

    public void Title(string title) => Console.Title = title;
    public void Color(ConsoleColor color) => Console.ForegroundColor = color;

    public void Reset()
    {
        Console.BackgroundColor = ConsoleColor.Black;
        Console.ForegroundColor = ConsoleColor.Gray;
        try { Console.Clear(); } catch (IOException) { }
    }
}

/// <summary>
/// A Run in phases in a console window (Akari.ps1's -Resume and One-click branches): the banner, the live log, then
/// either the restart or the summary and "Press Enter to close this window".
/// </summary>
public sealed class RunConsole(TextWriter output, TextReader input, IConsoleLook look)
{
    private Core.Runs.RunProgress? progress;
    private bool barOn;

    private sealed class Relay(Action<Core.Runs.RunProgress> report) : IProgress<Core.Runs.RunProgress>
    {
        public void Report(Core.Runs.RunProgress value) => report(value);
    }

    /// <summary>The console's bottom progress bar (Console.ps1's Show-AkariConsoleBar): drawn on the last line and
    /// wiped around every log line. Quiet test consoles do not draw it.</summary>
    public void ShowProgress(Core.Runs.RunProgress p)
    {
        progress = p;
        if (look.Vt) DrawBar();
    }

    private void ClearBar()
    {
        if (barOn) { output.Write("\r\u001b[2K"); barOn = false; }
    }

    private void StopBar()
    {
        progress = null;
        ClearBar();
    }

    private void DrawBar()
    {
        if (progress is not { } p || !look.Vt) return;
        var width = Math.Max(12, Math.Min(28, (look.Width > 0 ? look.Width : 120) - 44));
        var pct = p.Total > 0 ? Math.Clamp((int)Math.Round(100.0 * p.Done / p.Total), 0, 100) : 0;
        var fill = (int)Math.Round(width * pct / 100.0);
        output.Write("\r\u001b[2K  [");
        output.Write(Fetch.Escape("#E11D2E"));
        output.Write(new string('=', fill));
        output.Write(Fetch.Escape("#3F3F46"));
        output.Write(new string('-', width - fill));
        output.Write(Fetch.FgReset);
        var text = $"  {pct,3}%  {p.Step}";
        var maxText = Math.Max(0, (look.Width > 0 ? look.Width : 120) - width - 12);
        if (text.Length > maxText) text = text[..maxText];
        output.Write(text);
        barOn = true;
    }

    /// <summary>Write-AkariConsoleLine: one log line in the console's look (Core's ConsoleLines); a phase also goes to
    /// the window's title.</summary>
    public void Line(string message)
    {
        var redraw = barOn;
        if (redraw) output.Write("\r\u001b[2K");
        if (Core.Runs.ConsoleLines.Title(message) is { } title) look.Title(title);
        foreach (var s in Core.Runs.ConsoleLines.Format(message, DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)))
        {
            if (s.Text.Length == 0) { output.WriteLine(); continue; }
            look.Color(s.Color);
            output.Write(s.Text);
        }
        look.Color(ConsoleColor.Gray);
        output.WriteLine();
        if (redraw) { barOn = false; DrawBar(); }
    }

    /// <summary>Write-AkariSegments: a palette colour (24-bit when the console takes it, else its ConsoleColor).</summary>
    private void Ink(string color)
    {
        if (look.Vt) output.Write(Fetch.Escape(color));
        else look.Color(Fetch.Fallback(color));
    }

    private void Segments(IEnumerable<Fetch.Segment> segments)
    {
        foreach (var s in segments) { Ink(s.Color); output.Write(s.Text); }
        if (look.Vt) output.Write(Fetch.FgReset); else look.Color(ConsoleColor.Gray);
        output.WriteLine();
    }

    /// <summary>Write-AkariBanner: the title, the coloured logo beside this PC's facts (the fetch), the header under it.</summary>
    public void Banner(string line)
    {
        look.Title("AkariOS (Administrator) - keep this window open");
        look.Reset();
        output.WriteLine();
        var files = CatalogFiles.Live;
        var art = files.Exists(Core.Runs.Banner.ArtFile) ? Core.Runs.Banner.Art(files.ReadText(Core.Runs.Banner.ArtFile)) : [];
        var width = 120;
        if (art.Count > 0)
        {
            FetchFacts facts;
            try { facts = look.Facts(); } catch (Exception) { facts = new FetchFacts { User = Environment.UserName, Computer = Environment.MachineName }; }
            var lines = Fetch.Lines(facts, DateTime.Now);
            // widen the console so the logo and facts sit side by side; best effort
            look.Widen(2 + art.Max(r => r.Length) + 4 + 14 + (lines.Count > 0 ? lines.Max(l => l.Value.Length) : 0) + 2);
            width = Math.Max(80, look.Width - 1);
            foreach (var row in Fetch.Rows(art, lines, facts.User, facts.Computer, width)) Segments(row);
        }
        // the header: what runs and the version, a rule, what to expect
        output.WriteLine();
        Segments([new($"  {line}", "White"), new($"  AkariOS {Core.AkariInfo.Version}", "DarkGray")]);
        Segments([new($"  {new string(Core.Runs.ConsoleLines.Rule, Math.Min(width - 2, Core.Runs.ConsoleLines.Width - 2))}", "DarkRed")]);
        Segments([new("  Keep this window open. Your PC may restart along the way; AkariOS carries on by itself.", "DarkGray")]);
        output.WriteLine();
    }

    /// <summary>--resume: the saved Run goes on (its user's HKCU: the engine is made for its Sid).</summary>
    public int Resume(Func<PhaseRun?> saved, Func<string, Engine> engine)
    {
        Banner("AkariOS is continuing...");
        var run = saved();
        if (run is null)
        {
            output.WriteLine("Nothing to continue.");
            return Wait(0);
        }
        var e = engine(run.Sid);
        return Finish(e, run, e.Phases(new Relay(ShowProgress)).Start(run));
    }

    /// <summary>One-click: the AkariOS preset's Run from its first phase (the restore point was made in the window).</summary>
    public int OneClick(Engine e, Preset preset)
    {
        Banner("AkariOS One-click is running...");
        return RunPreset(e, preset);
    }

    /// <summary>An AkariOS ISO's first sign-in: the AkariOS preset as One-click runs it (what the image already has comes
    /// back Already), with no restore point: the PC is new.</summary>
    public int FirstSignIn(Engine e)
    {
        Banner("AkariOS is finishing setting up Windows...");
        if (e.Presets.Find(Core.Iso.IsoWizard.Preset) is not { } preset)
        {
            output.WriteLine("The AkariOS preset is missing: open AkariOS from the Start menu and run One-click.");
            return Wait(1);
        }
        // the preset's own picks (no one to ask); a laptop gets no Ultimate Performance plan, as in One-click
        return RunPreset(e, OneClickPicks.Apply(preset, new OneClickChoices { Chassis = e.System.Chassis }));
    }

    private int RunPreset(Engine e, Preset preset)
    {
        e.Log.Write("Reading the apps and features on this PC...");
        var made = PresetRuns.Make(preset, e.Loaded, e.Services.Apps, revert: false, e.Services.UserSid ?? "");
        // the left-out Tweaks' reg.reg values: oneclick-registry leaves them out (run.json keeps them across restarts)
        made.Run.RegSkip = [.. OneClickPicks.RegSkip(preset.Skip, made.Tweaks)];
        foreach (var u in made.Unknown) e.Log.WriteFile($"Warning: preset {preset.Name}: '{u}' is not a Tweak here");
        return Finish(e, made.Run, e.Phases(new Relay(ShowProgress)).Start(made.Run));
    }

    private int Finish(Engine e, PhaseRun run, PhasesStatus status)
    {
        StopBar();
        if (status == PhasesStatus.Restarting) return 0;
        Phases.Summary(run.Outcomes, e.Log);
        return Wait(run.Outcomes.Any(o => o.Kind == Core.Runs.OutcomeKind.Failed) ? 1 : 0);
    }

    private int Wait(int code)
    {
        StopBar();
        output.WriteLine();
        look.Color(ConsoleColor.DarkGray);
        output.WriteLine("  Press Enter to close this window.");
        look.Color(ConsoleColor.Gray);
        input.ReadLine();
        return code;
    }
}
