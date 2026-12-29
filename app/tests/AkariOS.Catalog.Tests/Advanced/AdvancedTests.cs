using System.Text.Json;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Advanced.Security;
using AkariOS.Catalog.Advanced.SystemTweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Advanced;

/// <summary>g9: Hardware › Input and Advanced › Security / System (not the Safe Mode ones) on a test key and fakes,
/// compared with the PowerShell blocks run with recorders (Oracle/Invoke-TweakBlocks.ps1).</summary>
public sealed class AdvancedTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    private const string Windows11Mm = "ApplicationLaunchPrefetching={0};ApplicationPreLaunch={0};OperationAPI={0};PageCombining=False;MemoryCompression=True;MaxOperationAPIFiles={1}";


    // ---- Hardware › Input

    [Fact]
    public void Background_polling_reads_and_writes_each_of_its_values()
    {
        const string key = @"HKCU:\Control Panel\Mouse";
        var t = _h.Tweak("input-background-polling-uncapped");
        Assert.Equal("Default", _h.Engine.States.ChoiceValue(t));
        Assert.Equal(TweakState.Default, _h.State(t.Id));

        Assert.Equal(OutcomeKind.Applied, _h.Run(t.Id, TweakMode.Apply, "50Hz").Kind);
        Assert.Equal((1u, 20u), ((uint)_h.Get(key, "RawMouseThrottleEnabled")!, (uint)_h.Get(key, "RawMouseThrottleDuration")!));
        Assert.Equal("50Hz", _h.Engine.States.ChoiceValue(t));

        Assert.Equal(OutcomeKind.Applied, _h.Run(t.Id, TweakMode.Apply).Kind);
        Assert.Equal(0u, _h.Get(key, "RawMouseThrottleEnabled"));
        Assert.Null(_h.Get(key, "RawMouseThrottleDuration"));
        Assert.Equal(("Uncapped", TweakState.Optimized), (_h.Engine.States.ChoiceValue(t), _h.State(t.Id)));

        _h.Set(key, "RawMouseThrottleDuration", 8, "DWord");
        Assert.Null(_h.Engine.States.ChoiceValue(t));

        Assert.Equal(OutcomeKind.Reverted, _h.Run(t.Id, TweakMode.Revert).Kind);
        Assert.Null(_h.Get(key, "RawMouseThrottleEnabled"));
        Assert.Null(_h.Get(key, "RawMouseThrottleDuration"));
        Assert.Equal("Default", _h.Engine.States.ChoiceValue(t));
    }

    // ---- Advanced › Security

    [Fact]
    public void Core_isolation_opens_system_information_and_windows_security()
    {
        Assert.Equal(OutcomeKind.Applied, _h.Run("security-open-core-isolation", TweakMode.Apply).Kind);
        Assert.Equal(["msinfo32.exe "], _h.Exe.Runs);
        Assert.Equal(["windowsdefender://coreisolation/"], _h.Launcher.Opened);
    }

    // ---- Advanced › System

    private static readonly string[] Apps =
        ["Microsoft.Windows.Search_cw5n1h2txyewy", "ShellExperienceHost_cw5n1h2txyewy", "Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy"];

    // a %SystemRoot% as Windows has it: the three app folders in SystemApps, mobsync.exe in System32
    private string Windows(string name)
    {
        var root = _h.Folder(name);
        foreach (var a in Apps) File.WriteAllText(Path.Combine(_h.Folder($@"{name}\SystemApps\{a}"), "app.txt"), a);
        File.WriteAllText(Path.Combine(_h.Folder($@"{name}\System32"), "mobsync.exe"), "");
        return root;
    }

    [Fact]
    public void Start_search_shell_fails_when_a_folder_stays_in_use()
    {
        var root = Windows("Windows");
        using var held = File.Open(Path.Combine(root, "System32", "mobsync.exe"), FileMode.Open, FileAccess.Read, FileShare.None);
        var o = _h.Run("system-start-search-shell-off", TweakMode.Apply);
        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Contains("in use", o.Message);
        // the three folders at the first try, then five tries for mobsync.exe, each stopping the file's 21 programs
        var stop = FileData.AssignedList(_h.Engine.Files, _h.Tweak("system-start-search-shell-off").Source, "stop");
        Assert.Equal(21, stop.Count);
        Assert.Equal((3 + 5) * stop.Count, _h.Processes.Stopped.Count);
    }

    // takeown runs, as the oracle writes them ("own %SystemRoot%\…")
    private List<string> Owned()
    {
        var root = _h.Folder("Windows");
        return _h.Exe.Runs.Where(r => r.StartsWith("takeown.exe ", StringComparison.Ordinal))
            .Select(r => "own %SystemRoot%" + r.Split('"')[1][root.Length..]).ToList();
    }

    // every move the PowerShell block made is done in the C# copy: from gone, to there
    private static void AssertMoved(IReadOnlyList<string> ps, string root)
    {
        var moves = Of(ps, "move");
        Assert.Equal(4, moves.Count);
        foreach (var m in moves.Select(l => l[5..].Split('|')))
        {
            Assert.False(Exists(m[0].Replace("%SystemRoot%", root)), m[0]);
            Assert.True(Exists(m[1].Replace("%SystemRoot%", root)), m[1]);
        }
        static bool Exists(string p) => File.Exists(p) || Directory.Exists(p);
    }
}
