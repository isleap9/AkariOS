using System.Text.Json;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Apps;

/// <summary>
/// The installs with code (N5c) against their PowerShell blocks (Oracle/Invoke-TweakBlocks.ps1): a Winget Tweak's
/// Before / After, a download's Detect / Apply. The same programs run, downloads, shortcuts, waits, services,
/// processes and tasks touched, registry writes, and the same files (names and bytes) left in each side's own copy of
/// the folders.
/// </summary>
public sealed class InstallTests : IDisposable
{
    private readonly TweakHarness _h = new();
    private readonly AppRoots _cs;
    private readonly AppRoots _ps;

    public InstallTests()
    {
        var s = _h.Engine.Services;
        _cs = new AppRoots(s.Windows, s.ProgramFiles, s.ProgramFilesX86, s.ProgramData, s.Public, _h.Folder("User"), s.LocalAppData);
        _ps = new AppRoots(_h.Folder("ps-Windows"), _h.Folder("ps-pf"), _h.Folder("ps-pf86"), _h.Folder("ps-data"), _h.Folder("ps-public"), _h.Folder("ps-user"), _h.Folder("ps-local"));
        const string folders = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";
        _h.Set(folders, "AppData", _cs.User, "String");
        _h.Set(folders, "Local AppData", _cs.User, "String");
    }

    public void Dispose() => _h.Dispose();

    private void Files(params string[] files)
    {
        foreach (var f in files) { _cs.Add(f); _ps.Add(f); }
    }

    /// <summary>A running program, with its exe path or none.</summary>
    private void Process(string name, string? path = null)
    {
        _h.Processes.Names.Add(name);
        if (path is not null) _h.Processes.Paths[name] = path;
    }


    // Oracle.Run never gets an empty argument
    private static string Joined(IEnumerable<string> items) => items.Any() ? string.Join(";", items) : ";";

    /// <summary>What the PowerShell block did, as comparable lines (paths as %Root%, a program by its file name).</summary>
    private List<string> PsDid(IEnumerable<string> lines) => lines.Select(l =>
    {
        var (kind, rest) = (l.Split(' ', 2)[0], l.Split(' ', 2).ElementAtOrDefault(1) ?? "");
        return kind switch
        {
            "run" => $"run {Path.GetFileName(rest.Split('|')[0])} {_ps.Vars(rest.Split('|', 2)[1])}",
            "open" => $"run {Path.GetFileName(rest)} ",
            "download" or "web" or "shortcut" or "wait" or "stop" or "stopservice" or "delservice" => $"{kind} {_ps.Vars(rest)}",
            "unregister" => $"unregister {rest.Split('|')[1]}",
            _ => null,
        };
    }).OfType<string>().Order(StringComparer.Ordinal).ToList();

    /// <summary>The same lines from the C# side's fakes.</summary>
    private List<string> CsDid()
    {
        var did = new List<string>();
        did.AddRange(_h.Exe.Full.Select(f => f.Split('|')).Select(f => $"run {Path.GetFileName(f[0])} {_cs.Vars(f[1])}"));
        did.AddRange(_h.Downloads.Saved.Select(s => $"download {_cs.Vars(s)}"));
        did.AddRange(_h.Http.Saved.Select(s => $"web {_cs.Vars(s)}"));
        did.AddRange(_h.Shortcuts.Made.Select(m => $"shortcut {Path.GetFileNameWithoutExtension(m.Key)}|{_cs.Vars(m.Value)}"));
        did.AddRange(_h.Processes.Waited.Select(w => $"wait {w}"));
        did.AddRange(_h.Processes.Stopped.Select(s => $"stop {s}"));
        did.AddRange(_h.Services.Calls.Select(c => c.StartsWith("stop ", StringComparison.Ordinal) ? $"stopservice {c[5..]}" : $"delservice {c[7..]}"));
        did.AddRange(_h.Tasks.Unregistered.Select(t => $"unregister {t.Name}"));
        return did.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>The C# side of one block against the PowerShell lines: what it did, the registry, the folders.</summary>
    private void AssertSame(List<string> ps)
    {
        Assert.Equal(PsDid(ps), CsDid());
        if (ps.Any(l => l.Split(' ')[0] is "set" or "remove" or "delkey" or "newkey")) AssertWrites(_h, ps);
        Assert.Equal(_ps.Contents(), _cs.Contents());
        Assert.Equal(_ps.Tree(), _cs.Tree());
    }

    private ITweakCode Code(string id) => _h.Engine.Codes[id];

    /// <summary>A Winget Tweak's After (Apply), C# and PowerShell.</summary>
    private void AssertSameAfter(JsonElement ps, string id)
    {
        Code(id).After(_h.Tweak(id), _h.Engine.Context, TweakMode.Apply);
        AssertSame(Lines(ps, id, "After.Apply"));
    }

    [Fact]
    public void Every_install_is_native_now() => Assert.All(
        TweakHarness.All.Where(t => t.Section == "Apps" && t.Category == "Install"),
        t => Assert.Null(Runner.NotNative(_h.Tweak(t.Id))));

    private const string Run = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunLM = @"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";

    private const string ActiveSetup = @"HKLM:\Software\Microsoft\Active Setup\Installed Components";

    // the updaters of Brave, Google (Chrome) and Helium, and something else that stays
    private void Updaters()
    {
        foreach (var s in new[] { "brave", "bravem", "BraveElevationService", "gupdate", "gupdatem", "GoogleChromeElevationService", "HeliumUpdate", "Spooler" })
            _h.Services.Installed[s] = "Automatic";
        foreach (var t in new[] { "BraveSoftwareUpdateTaskMachineCore", "GoogleUpdateTaskMachineUA", "HeliumUpdater", "OneDrive Reporting Task" })
            _h.Tasks.All[new ScheduledTask("\\", t)] = true;
        _h.Set($@"{ActiveSetup}\{{8A69D345-D564-463c-AFF1-A69D9E530F96}}", "(default)", "Google Chrome", "String");
        _h.Set($@"{ActiveSetup}\{{AFE6A462-C574-4B8A-AF43-4CC60DF4563B}}", "(default)", "Brave", "String");
        _h.Set($@"{ActiveSetup}\{{89820200-ECBD-11cf-8B85-00AA005B4340}}", "(default)", "Windows Desktop Update", "String");
    }

    /// <summary>A download's Detect (not there), then its Apply through the Runner, against PowerShell's; done after.</summary>
    private void AssertSameApply(JsonElement ps, string id, bool detects = true)
    {
        if (detects)
        {
            Assert.Equal("False", Result(ps, id));
            Assert.Equal(TweakState.Default, Code(id).Detect(_h.Tweak(id), _h.Engine.Context));
        }
        Assert.Equal(OutcomeKind.Applied, _h.Run(id, TweakMode.Apply).Kind);
        AssertSame(Lines(ps, id, "Apply"));
    }

    [Fact]
    public void The_microsoft_store_comes_back_registered_from_the_disk()
    {
        var store = _h.Folder("Store");
        File.WriteAllText(Path.Combine(store, "AppxManifest.xml"), "<Package/>");
        var pm = new StorePackages(store);
        var log = new Core.MemoryLog();
        var apps = new Core.Apps.AppPackages(pm, new NoDism(), log);
        var services = _h.Engine.Services;
        var c = new TweakContext(_h.Engine.Registry, _h.Pc, _h.Engine.Files, log, new TweakServices
        {
            Apps = apps,
            Winget = new Core.Apps.Winget(new NoWinget(), pm, _h.Http, apps, _h.Exe, log, _h.Folder("temp"), services.Windows, _ => { }),
        });
        var code = Code("install-microsoft-store");
        var t = _h.Tweak("install-microsoft-store");
        Assert.Equal(TweakState.Default, code.Detect(t, c));
        code.Apply(t, c, null);
        Assert.Equal([$@"register {store}\AppxManifest.xml"], pm.Calls);
        Assert.Equal(TweakState.Optimized, code.Detect(t, c));
    }

    /// <summary>The Store's files on the disk, not registered for the user; registering its manifest brings it back.</summary>
    private sealed class StorePackages(string folder) : Core.Apps.IPackageManager
    {
        private bool _registered;
        public List<string> Calls { get; } = [];
        private Core.Apps.AppPackage Store(string name) =>
            new(name, $"{name}_22410.1401.6.0_x64__8wekyb3d8bbwe", $"{name}_8wekyb3d8bbwe", folder, false, false, false, false);
        public IReadOnlyList<Core.Apps.AppPackage> AllUsers() => _registered ? [Store("Microsoft.WindowsStore")] : [Store("Microsoft.WindowsStoreLeftover")];
        public void Register(string manifest) { Calls.Add($"register {manifest}"); _registered = true; }
        public void Remove(string fullName) => Calls.Add($"remove {fullName}");
        public void RegisterByFamily(string family) => Calls.Add($"register-family {family}");
        public void Add(string file) => Calls.Add($"add {file}");
        public IReadOnlyList<Core.Apps.ProvisionedApp> ProvisionedApps() => [];
        public void Deprovision(string family) => Calls.Add($"deprovision {family}");
    }

    private sealed class NoDism : Core.Apps.IDism
    {
        public IReadOnlyList<Core.Apps.DismItem> Capabilities() => [];
        public IReadOnlyList<Core.Apps.DismItem> Features() => [];
        public string? CapabilityState(string name) => null;
        public string? FeatureState(string name) => null;
        public void RemoveCapability(string name) { }
        public void DisableFeature(string name) { }
    }

    private sealed class NoWinget : Core.Apps.IWinget
    {
        public Core.Apps.WingetResult Run(params string[] arguments) => throw new InvalidOperationException("winget is not needed here");
    }

}
