using System.IO;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.App.Tests;

/// <summary>
/// The CLI on fixture Tweaks and a test key (rule 12: never the machine's registry; the real engine can't even be
/// made here). Every run is in-process: the exe itself is never started.
/// </summary>
public sealed class CliTests : IDisposable
{
    private readonly string _root = $@"Software\AkariTest\{Guid.NewGuid():N}";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-cli-{Guid.NewGuid():N}");
    private readonly MemoryLog _log = new();
    private readonly FixtureFiles _files = new();
    private bool _admin = true;

    public CliTests()
    {
        _files.AddTweaks(
            Core.Tests.FixtureTweaks.Create("theme-code", name: "theme-code", section: "Customize", category: "Theme", description: "x",
                blocks: ["Apply", "Revert"], source: "src/Tweaks/Customize/Theme/theme-code.ps1"),
            Core.Tests.FixtureTweaks.Create("gaming-a", name: "gaming-a", section: "Optimize", category: "Gaming", description: "x",
                registry: [Core.Tests.FixtureTweaks.ValueRow(@"HKCU:\Software\Akari", "A", "DWord", 0, 1)],
                source: "src/Tweaks/Optimize/Gaming/gaming-a.ps1"),
            Core.Tests.FixtureTweaks.Create("gaming-b", name: "gaming-b", section: "Optimize", category: "Gaming", description: "x", reboot: true,
                registry: [Core.Tests.FixtureTweaks.ValueRow(@"HKCU:\Software\Akari", "B", "DWord", 0, 1)],
                source: "src/Tweaks/Optimize/Gaming/gaming-b.ps1"));
        _files.Add("src/Presets/AkariOS.json", """{ "Name": "AkariOS", "Phases": [ { "Name": "1", "Tweaks": [ "gaming-a" ] }, { "Name": "2", "Boot": "SafeMode", "Tweaks": [] } ] }""");
        _files.Add("src/Presets/Mine.json", """{ "Name": "Mine", "Tweaks": [ "gaming-a", "gaming-b", "not-here" ] }""");
    }

    public void Dispose()
    {
        using var hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        hkcu.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private sealed class Pc : ISystemInfo
    {
        public int Build => 26100;
        public string Edition => "Professional";
        public Chassis Chassis => Chassis.Desktop;
        public IReadOnlyList<Gpu> Gpus => [];
        public IReadOnlyList<string> GpuDevices => [];
    }

    private sealed class NoExplorer : IExplorer
    {
        public void Restart() { }
    }

    /// <summary>The next boot and the restart, recorded.</summary>
    private sealed class FakeBoot : IRunBoot
    {
        public List<string> Steps { get; } = [];
        public List<(string Boot, bool Window)> Nexts { get; } = [];
        public void Next(string boot, bool window = false) { Nexts.Add((boot, window)); Steps.Add($"next {boot}"); }
        public void SafeBoot(bool on) => Steps.Add($"safeboot {on}");
        public void Restart(int seconds) => Steps.Add($"restart {seconds}");
    }

    private readonly FakeBoot _boot = new();
    private bool _safeMode;

    private RunStore Store => new(Path.Combine(_dir, "run.json"), () => _boot.Steps.Add("clear"));

    private RegistryEngine Registry => new(new RedirectedRegistryPaths(_root));

    private Engine Make() => new()
    {
        RunStore = Store,
        RunBoot = _boot,
        CatalogLoader = () => _files.Load(),
        InSafeMode = () => _safeMode,
        Files = _files,
        Registry = Registry,
        System = new Pc(),
        Log = _log,
        Remembered = new JsonRememberedState(Path.Combine(_dir, "state.json")),
        Explorer = new NoExplorer(),
        Presets = new PresetStore(_files, Path.Combine(_dir, "presets"), Path.Combine(_dir, "lastused.json"), _log),
        Codes = new Dictionary<string, ITweakCode>(),
        IsAdmin = () => _admin,
    };

    private (int Code, string Out, string Err) Cli(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = AkariOS.App.Cli.Run(args, o, e, Make);
        return (code, o.ToString().Replace("\r\n", "\n"), e.ToString());
    }

    [Fact]
    public void Prints_the_version_without_an_engine()
    {
        var o = new StringWriter();
        Assert.Equal(0, AkariOS.App.Cli.Run(["--version"], o, new StringWriter(), () => throw new InvalidOperationException("no engine for --version")));
        Assert.Equal($"AkariOS-Native {AkariInfo.Version}", o.ToString().Trim());
    }

    [Fact]
    public void Lists_every_tweak_with_its_state()
    {
        var (code, output, _) = Cli("--list");
        Assert.Equal(0, code);
        var lines = output.TrimEnd().Split('\n');
        Assert.StartsWith("Id ", lines[0]);
        Assert.EndsWith("State   Native", lines[0]);
        Assert.Equal(["theme-code", "gaming-a", "gaming-b"], lines.Skip(2).Select(l => l.Split(' ')[0]));
        Assert.Matches(@"^gaming-a\s+Toggle\s+Optimize\s+Gaming\s+Safe\s+Custom\s+yes$", lines[3]);
        Assert.Matches(@"^theme-code\s+.*\s+Unknown\s+no$", lines[2]);
    }

    [Fact]
    public void Applies_and_reverts_with_outcome_lines()
    {
        var (code, output, _) = Cli("--apply", "gaming-a,gaming-b");
        Assert.Equal(0, code);
        Assert.Equal("Applied   gaming-a\nApplied   gaming-b\nReboot pending\n", output);
        Assert.Equal(0u, Registry.GetValue(@"HKCU:\Software\Akari", "A"));
        Assert.Equal(["Applied   gaming-a", "Applied   gaming-b"], _log.FileLines.Where(l => !l.StartsWith("Warning:", StringComparison.Ordinal)));

        (code, output, _) = Cli("--revert", "gaming-a", "gaming-b");
        Assert.Equal((0, "Reverted  gaming-a\nReverted  gaming-b\nReboot pending\n"), (code, output));
        Assert.Equal(("Already   gaming-a\n"), Cli("--revert", "gaming-a").Out);
    }

    [Fact]
    public void A_failure_exits_1()
    {
        var (code, output, _) = Cli("--apply", "no-such-tweak,theme-code");
        Assert.Equal(1, code);
        Assert.Contains("Failed    no-such-tweak  Unknown tweak id", output);
        Assert.Contains("Failed    theme-code  only the PowerShell app can run it yet", output);
    }

    [Fact]
    public void Runs_a_preset_and_warns_about_unknown_ids()
    {
        var (code, output, error) = Cli("--preset", "mine");
        Assert.Equal(0, code);
        Assert.StartsWith("Applied   gaming-a\nApplied   gaming-b\n", output);
        Assert.Contains("Warning: preset Mine: 'not-here' is not a Tweak here", error);
        (code, output, _) = Cli("--revert-preset", "Mine");
        Assert.Equal((0, "Reverted  gaming-b\nReverted  gaming-a\nReboot pending\n"), (code, output));
    }

    [Fact]
    public void A_preset_in_phases_restarts_between_them_and_resumes()
    {
        var (code, output, error) = Cli("--preset", "AkariOS");
        Assert.Equal((0, "Applied   gaming-a\n", ""), (code, output, error));
        Assert.Equal(0u, Registry.GetValue(@"HKCU:\Software\Akari", "A"));
        Assert.Equal(["next SafeMode", "restart 5"], _boot.Steps);
        Assert.Equal(1, Store.Get()!.Next);

        // after the restart, in Safe Mode: the empty phase, then Safe Mode off, the Run done
        _safeMode = true;
        var console = new StringWriter();
        Assert.Equal(0, new RunConsole(console, new StringReader("\n"), new QuietConsole()).Resume(Store.Get, _ => Make()));
        Assert.Equal(["next SafeMode", "restart 5", "clear", "safeboot False"], _boot.Steps);
        Assert.Null(Store.Get());
        Assert.Contains("AkariOS is continuing in Safe Mode...", console.ToString());
        Assert.Contains("Press Enter to close this window.", console.ToString());
        Assert.Contains("Done: 1 applied", _log.Lines);
    }

    [Fact]
    public void Resume_with_nothing_saved_says_so()
    {
        var console = new StringWriter();
        Assert.Equal(0, new RunConsole(console, new StringReader("\n"), new QuietConsole()).Resume(() => null, _ => throw new InvalidOperationException("no engine")));
        Assert.Contains("Nothing to continue.", console.ToString());
    }

    [Fact]
    public void A_safe_mode_phase_of_a_window_run_still_resumes_in_the_console()
    {
        // Install AkariOS runs in the window; a Safe Mode phase resumes here, with the banner saying so
        var e = Make();
        var made = PresetRuns.Make(e.Presets.Find("AkariOS")!, e.Loaded, e.Services.Apps, revert: false, sid: "");
        made.Run.Window = true;
        var console = new StringWriter();
        Assert.Equal(0, new RunConsole(console, new StringReader("\n"), new QuietConsole()).Resume(() => made.Run, _ => e));
        Assert.Contains("AkariOS is continuing...", console.ToString());
        Assert.Equal([("SafeMode", true)], _boot.Nexts);
        Assert.Equal(["next SafeMode", "restart 5"], _boot.Steps);
        Assert.DoesNotContain("Press Enter", console.ToString());
    }

    [Theory]
    [InlineData("--preset", "nothing", "No preset 'nothing'")]
    [InlineData("--apply", "", "--apply needs Tweak ids")]
    [InlineData("--nope", "", "Unknown option '--nope'")]
    public void Usage_errors_exit_2(string option, string arg, string message)
    {
        var (code, _, error) = arg.Length == 0 ? Cli(option) : Cli(option, arg);
        Assert.Equal(2, code);
        Assert.Contains(message, error);
    }

    [Fact]
    public void A_dry_run_says_what_would_change_and_changes_nothing()
    {
        _admin = false;
        var runKey = Path.Combine(_dir, "run.json");
        var (code, output, error) = Cli("--dry-run", "--apply", "gaming-a");
        Assert.Equal(0, code);
        Assert.Equal("Dry run: 1 Apply, 1 change(s); nothing is changed.\ngaming-a  Custom -> Optimized\n", output);
        Assert.Equal("", error);
        Assert.Null(Registry.GetValue(@"HKCU:\Software\Akari", "A"));
        Assert.False(File.Exists(runKey));
        Assert.DoesNotContain(_log.FileLines, l => l.Contains("Applied", StringComparison.Ordinal) || l.Contains("Reverted", StringComparison.Ordinal));

        // a preset: its items in order and unknown ids warned about, apps and Actions reported as PowerShell does
        (code, output, error) = Cli("--dry-run", "--preset", "Mine");
        Assert.Equal(0, code);
        Assert.Equal("Dry run: preset Mine, 2 change(s); nothing is changed.\ngaming-a  Custom -> Optimized\ngaming-b  Custom -> Optimized\n", output);
        Assert.Contains("Warning: preset Mine: 'not-here' is not a Tweak here", error);
        Assert.Null(Registry.GetValue(@"HKCU:\Software\Akari", "B"));

        (code, output, _) = Cli("--dry-run", "--apply", "theme-code");
        Assert.Equal((0, "Dry run: 1 Apply, 1 change(s); nothing is changed.\ntheme-code  Unknown -> Optimized\n"), (code, output));
        (code, output, _) = Cli("--dry-run", "--revert", "theme-code");
        Assert.Equal((0, "Dry run: 1 Revert, 1 change(s); nothing is changed.\ntheme-code  Unknown -> Default\n"), (code, output));

        // already at its target (applied as admin first, then dry-run without elevation again)
        _admin = true;
        Assert.Equal(0, Cli("--apply", "gaming-a").Code);
        _admin = false;
        (code, output, _) = Cli("--dry-run", "--apply", "gaming-a");
        Assert.Equal((0, "Dry run: 1 Apply, 1 change(s); nothing is changed.\ngaming-a  Optimized\n"), (code, output));
    }

    [Fact]
    public void A_dry_run_needs_a_change_option()
    {
        foreach (var args in new[] { new[] { "--dry-run" }, new[] { "--dry-run", "--nope" } })
        {
            var (code, _, error) = Cli(args);
            Assert.Equal(2, code);
            Assert.Contains("A dry run says what", error);
        }
    }

    [Fact]
    public void Changes_need_an_elevated_console()
    {
        _admin = false;
        var (code, _, error) = Cli("--apply", "gaming-a");
        Assert.Equal(2, code);
        Assert.Contains("elevated", error);
        Assert.Null(Registry.GetValue(@"HKCU:\Software\Akari", "A"));
        Assert.Equal(0, Cli("--list").Code);
    }

    [Fact]
    public void Loader_errors_go_to_stderr_and_akari_log()
    {
        _files.AddProblem(new Core.Tweaks.Problem("src/Tweaks/Optimize/Gaming/broken.ps1", "Error", "Optimize/Gaming/broken.ps1: missing Name"));
        var (code, _, error) = Cli("--list");
        Assert.Equal(0, code);
        Assert.Contains("Error: src/Tweaks/Optimize/Gaming/broken.ps1: Optimize/Gaming/broken.ps1: missing Name", error);
        Assert.Contains(_log.FileLines, l => l.Contains("broken.ps1"));
    }

    [Fact]
    public void The_live_engine_cant_be_made_in_a_test() =>
        Assert.Throws<InvalidOperationException>(() => Engine.Live(new Dictionary<string, ITweakCode>(), new MemoryLog(), new MemorySourceFiles()));
}
