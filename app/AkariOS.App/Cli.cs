using System.IO;
using AkariOS.Core;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;

namespace AkariOS.App;

/// <summary>
/// The command line of AkariOS-Native.exe (src/Akari.ps1's CLI branch): --list, --apply id,id, --revert id,id,
/// --preset name|file.json, --revert-preset name|file.json, --version, and --dry-run with apply / revert / preset
/// (says what would change, reading States only: no elevation, no restore point, no history). Outcome lines are the
/// output (and go to akari.log), "Reboot pending" when one needs it; exit 1 when a change Failed, 2 for a usage error.
/// </summary>
public static class Cli
{
    public const string Usage = "Options: --list | --apply id,id | --revert id,id | --preset <name|file.json> | --revert-preset <name|file.json> | --version | --dry-run --apply id,id"
        + " (--resume: a Run in phases goes on after a restart in a console; --resume-window: a window Run (Install AkariOS) goes on in the window; --first-sign-in: an AkariOS ISO's first sign-in; RunOnce starts all three; --gpu-sign-in: the graphics cards' sign-in profiles and fan curves, a scheduled task starts it; --gpu-fans: the fan curves, the Graphics cards page starts it; --competitive <game.exe>: the game in Competitive Mode, no window, its desktop shortcut starts it)";

    /// <summary>A Run in phases going on after a restart in its own console window (Program), or for a window Run in
    /// the window's install screen: a normal-mode phase resumes in the window, a Safe Mode phase in the console.</summary>
    public static bool IsResume(string[] args) => args.Length > 0 && string.Equals(args[0], RunBoot.ResumeArgument, StringComparison.OrdinalIgnoreCase);

    /// <summary>A window Run (Install AkariOS) going on after a restart: the window opens on the install screen (Program).</summary>
    public static bool IsResumeWindow(string[] args) =>
        args.Length > 0 && string.Equals(args[0], RunBoot.ResumeWindowArgument, StringComparison.OrdinalIgnoreCase);

    /// <summary>An AkariOS ISO's first sign-in (the Default user's RunOnce, Core.Iso.IsoWizard): the AkariOS preset in
    /// One-click's console (Program).</summary>
    public static bool IsFirstSignIn(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Core.Iso.IsoWizard.FirstSignInArgument, StringComparison.OrdinalIgnoreCase);

    /// <summary>The graphics cards' sign-in profiles, no window (Core.Gpus.GpuSignIn's scheduled task).</summary>
    public static bool IsGpuSignIn(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Core.Gpus.GpuSignIn.Argument, StringComparison.OrdinalIgnoreCase);

    /// <summary>The fan curves' process, no window (Core.Gpus.GpuFanHost).</summary>
    public static bool IsGpuFans(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Core.Gpus.GpuFanHost.Argument, StringComparison.OrdinalIgnoreCase);

    /// <summary>A game in Competitive Mode, no window (N9: the shortcut CompetitiveViewModel makes).</summary>
    public static bool IsCompetitive(string[] args) =>
        args.Length > 0 && string.Equals(args[0], "--competitive", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// --competitive: a leftover session put back first, then one session for the game (found among the games for its
    /// name and Steam AppID, else by its file name) with the saved options; lines to akari.log. 0 when the game ran and
    /// closed, 1 when it didn't start or a session already runs, 2 for no game.
    /// </summary>
    public static int Competitive(string[] args, Core.Machine.Competitive.CompetitiveMode mode, Func<IReadOnlyList<Core.Machine.GameInfo>> games, IAkariLog log)
    {
        if (args.Length < 2 || args[1].Trim().Length == 0 || !File.Exists(args[1].Trim()))
        {
            log.WriteFile($"Error: --competitive needs a game's exe{(args.Length > 1 ? $": {args[1]} isn't there" : "")}");
            return 2;
        }
        var exe = args[1].Trim();
        if (mode.Leftover() is { } left)
            foreach (var n in mode.PutBack(left)) log.WriteFile($"Competitive Mode: {n}");
        if (mode.OtherRunning())
        {
            log.WriteFile("Competitive Mode: a session already runs");
            return 1;
        }
        var known = games().FirstOrDefault(g => string.Equals(g.Exe, exe, StringComparison.OrdinalIgnoreCase));
        var game = known is null ? new Core.Machine.Competitive.CompetitiveGame(exe, Path.GetFileNameWithoutExtension(exe)) : ViewModels.CompetitiveViewModel.GameOf(known);
        var result = mode.RunAsync(game, mode.Store.Options()).GetAwaiter().GetResult();
        return result.Kind == Core.Machine.Competitive.CompetitiveEnd.Ended ? 0 : 1;
    }

    /// <summary>True when the arguments ask for the console instead of the window.</summary>
    public static bool IsCli(string[] args) => args.Length > 0;

    /// <summary>Runs a command and returns the exit code. The engine is made only when the command needs it.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error, Func<Engine> engine)
    {
        var dryRun = args.Any(a => string.Equals(a, "--dry-run", StringComparison.OrdinalIgnoreCase));
        var argv = args.Where(a => !string.Equals(a, "--dry-run", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (argv.Length == 0)
        {
            if (dryRun)
            {
                error.WriteLine("A dry run says what --apply, --revert, --preset or --revert-preset would do.");
                return 2;
            }
            error.WriteLine($"Unknown option ''. {Usage}");
            return 2;
        }
        var option = argv[0].ToLowerInvariant();
        var rest = argv.Skip(1).SelectMany(a => a.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToList();
        if (dryRun && option is not ("--list" or "--version"))
        {
            if (option is not ("--apply" or "--revert" or "--preset" or "--revert-preset"))
            {
                error.WriteLine("A dry run says what --apply, --revert, --preset or --revert-preset would do.");
                return 2;
            }
            if (rest.Count == 0)
            {
                error.WriteLine($"{argv[0]} needs {(option.Contains("preset") ? "a preset name or file" : "Tweak ids")}. {Usage}");
                return 2;
            }
            // read-only: the plan and each Tweak's State now, nothing changes (no restore point, no history)
            var dry = Loaded(engine(), error);
            IReadOnlyList<PlanItem> items;
            string what;
            if (option is "--preset" or "--revert-preset")
            {
                var name = string.Join(' ', argv.Skip(1));
                var p = dry.Presets.Find(name);
                if (p is null)
                {
                    error.WriteLine($"No preset '{name}' (built-in, in {dry.Presets.UserFolder}, or a .json file).");
                    return 2;
                }
                var made = PresetRuns.Make(p, dry.Loaded, dry.Services.Apps, option == "--revert-preset", dry.Services.UserSid ?? "");
                foreach (var u in made.Unknown) error.WriteLine($"Warning: preset {p.Name}: '{u}' is not a Tweak here");
                items = [.. made.Run.Phases.SelectMany(x => x.Items)];
                what = $"preset {p.Name}";
            }
            else
            {
                var mode = option == "--apply" ? TweakMode.Apply : TweakMode.Revert;
                items = rest.Select(id => new PlanItem(id, mode)).ToList();
                what = $"{items.Count} {(mode == TweakMode.Apply ? "Apply" : "Revert")}";
            }
            output.WriteLine($"Dry run: {what}, {items.Count} change(s); nothing is changed.");
            foreach (var line in dry.Runner.DryRunLines(items, dry.Find)) output.WriteLine(line);
            return 0;
        }
        switch (option)
        {
            case "--version":
                output.WriteLine($"AkariOS-Native {AkariInfo.Version}");
                return 0;
            case "--list":
                return List(Loaded(engine(), error), output);
            case "--apply" or "--revert" or "--preset" or "--revert-preset" when rest.Count == 0:
                error.WriteLine($"{argv[0]} needs {(option.Contains("preset") ? "a preset name or file" : "Tweak ids")}. {Usage}");
                return 2;
            case "--apply" or "--revert":
                {
                    var e = Loaded(engine(), error);
                    if (!Admin(e, error)) return 2;
                    var mode = option == "--apply" ? TweakMode.Apply : TweakMode.Revert;
                    return Report(e.Runner.Run(rest, mode, e.Find), output, e.Log);
                }
            case "--preset" or "--revert-preset":
                {
                    var e = Loaded(engine(), error);
                    if (!Admin(e, error)) return 2;
                    return Preset(e, string.Join(' ', argv.Skip(1)), option == "--revert-preset", output, error);
                }
            default:
                error.WriteLine($"Unknown option '{argv[0]}'. {Usage}");
                return 2;
        }
    }

    // the loader's Problems: Warnings to akari.log only, Errors on stderr too (Write-AkariProblems)
    private static Engine Loaded(Engine e, TextWriter error)
    {
        foreach (var p in e.Loaded.Problems)
        {
            var line = $"{p.Level}: {p.File}: {p.Message}";
            e.Log.WriteFile(line);
            if (p.Level == "Error") error.WriteLine(line);
        }
        return e;
    }

    private static bool Admin(Engine e, TextWriter error)
    {
        if (e.IsAdmin()) return true;
        error.WriteLine("Run AkariOS-Native from an elevated console to Apply or Revert.");
        return false;
    }

    private static int List(Engine e, TextWriter output)
    {
        var states = e.States;
        var rows = e.Loaded.Tweaks
            .OrderBy(t => t.Section, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Category, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Id, StringComparer.OrdinalIgnoreCase)
            .Select(t => new[] { t.Id, t.Kind.ToString(), t.Section, t.Category, t.Risk.ToString(), states.Of(t).ToString(), Runner.NotNative(t) is null ? "yes" : "no" })
            .ToList();
        string[] head = ["Id", "Kind", "Section", "Category", "Risk", "State", "Native"];
        var widths = head.Select((h, i) => rows.Select(r => r[i].Length).Append(h.Length).Max()).ToArray();
        string Line(string[] cells) => string.Join(' ', cells.Select((c, i) => c.PadRight(widths[i]))).TrimEnd();
        output.WriteLine(Line(head));
        output.WriteLine(Line(widths.Select(w => new string('-', w)).ToArray()));
        foreach (var r in rows) output.WriteLine(Line(r));
        return 0;
    }

    private static int Preset(Engine e, string name, bool revert, TextWriter output, TextWriter error)
    {
        var p = e.Presets.Find(name);
        if (p is null)
        {
            error.WriteLine($"No preset '{name}' (built-in, in {e.Presets.UserFolder}, or a .json file).");
            return 2;
        }
        // wildcards (appx/*, capability/*, feature/*) mean what is on this PC; a preset with Phases restarts the PC
        // between them and goes on in a console after each restart (--resume)
        var made = PresetRuns.Make(p, e.Loaded, e.Services.Apps, revert, e.Services.UserSid ?? "");
        foreach (var u in made.Unknown) error.WriteLine($"Warning: preset {p.Name}: '{u}' is not a Tweak here");
        e.Phases().Start(made.Run);
        return Report(made.Run.Outcomes, output, e.Log);
    }

    private static int Report(IReadOnlyList<Outcome> outcomes, TextWriter output, IAkariLog log)
    {
        foreach (var o in outcomes)
        {
            var line = $"{o.Kind,-9} {o.Id}  {o.Message}".TrimEnd();
            output.WriteLine(line);
            log.WriteFile(line);
        }
        if (outcomes.Any(o => o.Reboot)) output.WriteLine("Reboot pending");
        return outcomes.Any(o => o.Kind == OutcomeKind.Failed) ? 1 : 0;
    }
}
