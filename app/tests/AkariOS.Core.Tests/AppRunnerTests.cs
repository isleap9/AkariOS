using AkariOS.Core.Apps;
using AkariOS.Core.Catalog;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>The Runner on the four data-list kinds' Entries and on Tweaks with a Winget field, over fake packages,
/// DISM and winget (src/Core/Loader.ps1's $AkariEntryKinds and Winget rules).</summary>
public sealed class AppRunnerTests : IDisposable
{
    private readonly TestKey _key = new();
    private readonly FakePackages _pm = new();
    private readonly FakeDism _dism = new();
    private readonly FakeWingetExe _winget = new();
    private readonly MemoryLog _log = new();
    private readonly List<string> _order = [];
    private readonly MemorySourceFiles _files = new();
    private readonly FixtureCatalog _catalog = new();

    public void Dispose() => _key.Dispose();

    /// <summary>Before / After of a Winget Tweak, recorded in the shared order.</summary>
    private sealed class Extras(List<string> order) : ITweakCode
    {
        public void Before(Tweak tweak, TweakContext c) => order.Add("Before");
        public void After(Tweak tweak, TweakContext c, TweakMode mode) => order.Add($"After {mode}");
    }

    private (Runner Runner, Engine Engine) Make()
    {
        var reg = new RegistryEngine(_key.Paths);
        var apps = new AppPackages(_pm, _dism, _log);
        var services = new TweakServices
        {
            Apps = apps,
            Winget = new Winget(_winget, _pm, new FakeDownloads(), apps, new RecordingExe(), _log, Path.GetTempPath(), @"C:\Windows", _ => { }),
        };
        var engine = new Engine
        {
            CatalogLoader = () => _catalog.Load(),
            Files = _files, Registry = reg, System = new FakeSystem(), Log = _log,
            Remembered = new JsonRememberedState(Path.Combine(Path.GetTempPath(), $"akari-apprunner-{Guid.NewGuid():N}.json")),
            Explorer = new NoExplorer(), Presets = null!, Codes = new Dictionary<string, ITweakCode>(), IsAdmin = () => true, Services = services,
        };
        Assert.DoesNotContain(engine.Loaded.Problems, p => p.Level == "Error");
        return (engine.Runner, engine);
    }

    private sealed class NoExplorer : IExplorer
    {
        public void Restart() { }
    }

    private static TweakGroup Group(string id, EntryKind kind, params Data.DataMap[] rows) =>
        new() { Id = id, Name = id, Section = "Apps", Category = kind.Button == "Install" ? "Install" : "Remove", EntryKind = kind, Source = "x", Rows = rows };

    private static AppPackage App(string name) => new(name, $"{name}_1_x64__8wekyb3d8bbwe", $"{name}_8wekyb3d8bbwe", null, false, false, false, false);

    private Outcome Run(Tweak t, TweakMode mode = TweakMode.Apply) => Make().Runner.Run(t, mode);

    [Fact]
    public void A_store_app_entry_is_removed_once()
    {
        _pm.Packages.Add(App("Microsoft.BingNews"));
        var entry = CatalogEntries.ResolveEntry([Group("appx", EntryKind.AppxRemove)], "appx/Microsoft.BingNews")!;
        Assert.Equal(new Outcome("appx/Microsoft.BingNews", TweakMode.Apply, OutcomeKind.Applied), Run(entry));
        Assert.Equal(["Microsoft.BingNews_1_x64__8wekyb3d8bbwe"], _pm.Removed);
        Assert.Equal(OutcomeKind.Already, Run(entry).Kind);
        Assert.Equal(OutcomeKind.Skipped, Run(entry, TweakMode.Revert).Kind);
    }

    [Fact]
    public void The_never_list_fails_with_why()
    {
        _pm.Packages.Add(App("Microsoft.Windows.ShellExperienceHost"));
        var entry = CatalogEntries.ResolveEntry([Group("appx", EntryKind.AppxRemove)], "appx/Microsoft.Windows.ShellExperienceHost")!;
        var o = Run(entry);
        Assert.Equal((OutcomeKind.Failed, "Microsoft.Windows.ShellExperienceHost is needed by Windows and is never removed"), (o.Kind, o.Message));
    }

    [Fact]
    public void Capabilities_and_features_go_and_want_a_restart()
    {
        _dism.Capabilities.Add(new("App.StepsRecorder~~~~0.0.1.0", "Installed"));
        _dism.Features.Add(new("WorkFolders-Client", "Enabled"));
        var cap = CatalogEntries.ResolveEntry([Group("capability", EntryKind.CapabilityRemove)], "capability/App.StepsRecorder~~~~0.0.1.0")!;
        var feat = CatalogEntries.ResolveEntry([Group("feature", EntryKind.FeatureDisable)], "feature/WorkFolders-Client")!;
        Assert.Equal(new Outcome(cap.Id, TweakMode.Apply, OutcomeKind.Applied, Reboot: true), Run(cap));
        Assert.Equal(new Outcome(feat.Id, TweakMode.Apply, OutcomeKind.Applied, Reboot: true), Run(feat));
        Assert.Equal(["remove-capability App.StepsRecorder~~~~0.0.1.0", "disable-feature WorkFolders-Client"], _dism.Changes);

        _dism.Capabilities[0] = new("App.StepsRecorder~~~~0.0.1.0", "NotPresent");
        Assert.Equal(OutcomeKind.Already, Run(cap).Kind);
    }

    [Fact]
    public void A_capability_Windows_keeps_for_good_is_skipped_not_failed()
    {
        _dism.Capabilities.Add(new("Windows.SmbDirect~~~~", "Installed"));
        _dism.Permanent.Add("Windows.SmbDirect~~~~");
        var cap = CatalogEntries.ResolveEntry([Group("capability", EntryKind.CapabilityRemove)], "capability/Windows.SmbDirect~~~~")!;
        var o = Run(cap);
        Assert.Equal(OutcomeKind.Skipped, o.Kind);
        Assert.Contains("0x800F0825", o.Message);
        Assert.Empty(_dism.Changes);
    }

    [Fact]
    public void A_store_restore_installs_its_store_id_once()
    {
        _pm.Packages.Add(App("Microsoft.WindowsStore"));
        var g = Group("store", EntryKind.StoreInstall, Data.DataMap.Of(("Name", "Microsoft.WindowsCalculator"), ("StoreId", "9WZDNCRFHVN5")));
        var entry = CatalogEntries.ResolveEntry([g], "store/Microsoft.WindowsCalculator")!;
        Assert.Equal(OutcomeKind.Applied, Run(entry).Kind);
        Assert.Contains("install --id 9WZDNCRFHVN5 --exact --source msstore --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", _winget.Calls);

        _pm.Packages.Add(App("Microsoft.WindowsCalculator"));
        Assert.Equal(OutcomeKind.Already, Run(entry).Kind);
    }

    private void Add(Tweak t) => _catalog.Add(t);

    private static Tweak AppTweak(string id, IReadOnlyList<string> winget, string? wingetSource = null, IReadOnlyList<string>? blocks = null, ITweakCode? code = null) =>
        FixtureTweaks.Create(id, name: id, kind: TweakKind.Action, section: "Apps", category: "Install",
            winget: winget, wingetSource: wingetSource, blocks: blocks, code: code);

    [Fact]
    public void A_winget_app_installs_each_id_unless_all_are_there()
    {
        Add(AppTweak("runtimes", ["Microsoft.VCRedist.2015+.x64", "Microsoft.DotNet.DesktopRuntime.8"]));
        var listed = new HashSet<string>();
        _winget.Answer = a => a[0] == "list" ? new(listed.Contains(a[2]) ? 0 : -1978335212, listed.Contains(a[2]) ? [a[2]] : []) : null;
        var (runner, engine) = Make();
        var t = engine.Find("runtimes")!;
        Assert.Equal(OutcomeKind.Applied, runner.Run(t, TweakMode.Apply).Kind);
        Assert.Equal(["install --id Microsoft.VCRedist.2015+.x64", "install --id Microsoft.DotNet.DesktopRuntime.8"],
            _winget.Calls.Where(c => c.StartsWith("install")).Select(c => string.Join(" ", c.Split(' ').Take(3))));

        listed.Add("Microsoft.VCRedist.2015+.x64");
        Assert.Equal(OutcomeKind.Applied, runner.Run(t, TweakMode.Apply).Kind);
        listed.Add("Microsoft.DotNet.DesktopRuntime.8");
        Assert.Equal(OutcomeKind.Already, runner.Run(t, TweakMode.Apply).Kind);
    }

    [Fact]
    public void Before_then_the_install_then_after()
    {
        Add(AppTweak("edge", ["Microsoft.Edge"], blocks: ["Before", "After"], code: new Extras(_order)));
        _winget.Answer = a => { if (a[0] == "install") _order.Add($"install {a[2]}"); return null; };
        var (runner, engine) = Make();
        Assert.True(engine.Find("edge")!.Native);
        Assert.Equal(OutcomeKind.Applied, runner.Run(engine.Find("edge")!, TweakMode.Apply).Kind);
        Assert.Equal(["Before", "install Microsoft.Edge", "After Apply"], _order);
    }

    [Fact]
    public void A_store_app_by_winget_uses_the_msstore_source()
    {
        _pm.Packages.Add(App("Microsoft.WindowsStore"));
        Add(AppTweak("notepad", ["9MSMLRH6LZF3"], wingetSource: "msstore"));
        var (runner, engine) = Make();
        Assert.Equal(OutcomeKind.Applied, runner.Run(engine.Find("notepad")!, TweakMode.Apply).Kind);
        Assert.Contains(_winget.Calls, c => c.StartsWith("list --id 9MSMLRH6LZF3 --exact --source msstore"));
        Assert.Contains(_winget.Calls, c => c.StartsWith("install --id 9MSMLRH6LZF3 --exact --source msstore"));
    }

    [Fact]
    public void A_failed_install_is_a_failed_outcome()
    {
        Add(AppTweak("steam", ["Valve.Steam"]));
        _winget.Answer = a => a[0] == "install" ? new(-1, ["Installer failed"]) : a[0] == "list" ? new(1, []) : null;
        var (runner, engine) = Make();
        var o = runner.Run(engine.Find("steam")!, TweakMode.Apply);
        Assert.Equal((OutcomeKind.Failed, "winget could not install Valve.Steam (0xFFFFFFFF): Installer failed"), (o.Kind, o.Message));
    }

    // ---- a Run of several removals (src/Core/Appx.ps1's batch)

    private static Tweak Entry(EntryKind kind, string group, string name) => CatalogEntries.ResolveEntry([Group(group, kind)], $"{group}/{name}")!;

    private IReadOnlyList<Outcome> RunAll(IReadOnlyList<Tweak> tweaks, List<Outcome>? each = null) =>
        Make().Runner.Run(tweaks.Select(t => new PlanItem(t.Id, TweakMode.Apply)), id => tweaks.FirstOrDefault(t => t.Id == id), each: each is null ? null : each.Add);

    [Fact]
    public void Several_store_apps_are_read_once_and_their_provisioned_copies_go_together()
    {
        foreach (var n in new[] { "A", "B", "C" })
        {
            _pm.Packages.Add(App(n));
            _pm.Provisioned.Add(new(n, $"{n}_8wekyb3d8bbwe"));
        }
        var each = new List<Outcome>();
        var got = RunAll([.. new[] { "A", "B", "C", "Gone" }.Select(n => Entry(EntryKind.AppxRemove, "appx", n))], each);
        Assert.Equal([OutcomeKind.Applied, OutcomeKind.Applied, OutcomeKind.Applied, OutcomeKind.Already], got.Select(o => o.Kind));
        Assert.Equal(got, each);
        Assert.Equal((1, 1), (_pm.Reads, _pm.ProvisionedReads));
        Assert.Equal(["deprovision A_8wekyb3d8bbwe", "deprovision B_8wekyb3d8bbwe", "deprovision C_8wekyb3d8bbwe"], _pm.Changes);
        Assert.Equal(["A_1_x64__8wekyb3d8bbwe", "B_1_x64__8wekyb3d8bbwe", "C_1_x64__8wekyb3d8bbwe"], _pm.Removed);
    }

    private IReadOnlyList<Outcome> Capabilities() => RunAll([.. new[] { "One~~~~", "Two~~~~", "Three~~~~" }.Select(n => Entry(EntryKind.CapabilityRemove, "capability", n))]);

    [Fact]
    public void Several_capabilities_go_in_one_dism_call_and_one_it_left_goes_alone()
    {
        foreach (var n in new[] { "One~~~~", "Two~~~~", "Three~~~~", "Stays~~~~" }) _dism.Capabilities.Add(new(n, "Installed"));
        _dism.OnExe = _ => { _dism.Capabilities.RemoveAll(c => c.Name is "One~~~~" or "Two~~~~"); return 0; };
        Assert.All(Capabilities(), o => Assert.Equal(OutcomeKind.Applied, o.Kind));
        Assert.Equal(["dism /Online /Remove-Capability /CapabilityName:One~~~~ /CapabilityName:Two~~~~ /CapabilityName:Three~~~~ /NoRestart /Quiet",
            "remove-capability Three~~~~"], _dism.Changes);
    }

    [Fact]
    public void With_no_dism_call_they_go_one_by_one_and_a_permanent_one_is_skipped()
    {
        foreach (var n in new[] { "One~~~~", "Two~~~~", "Three~~~~" }) _dism.Capabilities.Add(new(n, "Installed"));
        _dism.Permanent.Add("Two~~~~");
        Assert.Equal([OutcomeKind.Applied, OutcomeKind.Skipped, OutcomeKind.Applied], Capabilities().Select(o => o.Kind));
        Assert.Equal(["remove-capability One~~~~", "remove-capability Three~~~~"], _dism.Changes.Where(c => !c.StartsWith("dism ")));
    }

    [Fact]
    public void Several_features_go_in_one_dism_call()
    {
        foreach (var n in new[] { "One", "Two", "Stays" }) _dism.Features.Add(new(n, "Enabled"));
        _dism.OnExe = _ => { _dism.Features.RemoveAll(f => f.Name != "Stays"); return 3010; };
        var got = RunAll([.. new[] { "One", "Two" }.Select(n => Entry(EntryKind.FeatureDisable, "feature", n))]);
        Assert.All(got, o => Assert.Equal((OutcomeKind.Applied, true), (o.Kind, o.Reboot)));
        Assert.Equal(["dism /Online /Disable-Feature /FeatureName:One /FeatureName:Two /NoRestart /Quiet"], _dism.Changes);
    }

    [Fact]
    public void A_feature_that_went_with_another_counts_as_done()
    {
        foreach (var n in new[] { "One", "Two", "Stays" }) _dism.Features.Add(new(n, "Enabled"));
        // dism left both; One's removal takes Two along, and Windows then refuses Two
        _dism.OnExe = _ => 1;
        _dism.Permanent.Add("Two");
        _dism.OnDisable = _ => _dism.Features.RemoveAll(f => f.Name is "One" or "Two");
        Assert.Equal([OutcomeKind.Applied, OutcomeKind.Applied], Features().Select(o => o.Kind));
    }

    private IReadOnlyList<Outcome> Features() => RunAll([.. new[] { "One", "Two" }.Select(n => Entry(EntryKind.FeatureDisable, "feature", n))]);

    [Fact]
    public void The_summary_names_the_slowest_changes()
    {
        var o = new[] { 0.4, 2.0, 61.5 }.Select((s, n) => new Outcome($"t{n}", TweakMode.Apply, OutcomeKind.Applied) { Seconds = s }).ToList();
        Assert.Equal(["     61.5 s  t2", "      2.0 s  t1"], Phases.Slowest(o));
        Assert.Equal("Applied   t2    (61.5 s)", Phases.OutcomeLine(o[2]));
        Assert.Equal(new Outcome("t1", TweakMode.Apply, OutcomeKind.Applied), o[1]);
        Assert.Empty(Phases.Slowest(o.Take(1)));
    }

    [Fact]
    public void A_hive_still_held_is_tried_again_for_three_seconds()
    {
        var (n, slept) = (0, TimeSpan.Zero);
        Assert.True(AppSettings.Retry(() => ++n == 3, t => slept += t));
        Assert.Equal((3, TimeSpan.FromMilliseconds(500)), (n, slept));
        slept = TimeSpan.Zero;
        Assert.False(AppSettings.Retry(() => false, t => slept += t));
        Assert.Equal(TimeSpan.FromSeconds(3), slept);
    }

    [Fact]
    public void Every_kind_is_native_now() =>
        Assert.Equal(["AppxRemove", "CapabilityRemove", "FeatureDisable", "StoreInstall"], EntryKind.All.Select(k => k.Name));
}
