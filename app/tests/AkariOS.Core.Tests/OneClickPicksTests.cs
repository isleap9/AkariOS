using AkariOS.Core.Machine;
using AkariOS.Core.Catalog;
using AkariOS.Core.Presets;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>OneClickPicks against the real AkariOS preset and Tweaks (src/Core/Presets.ps1's One-click picks, as
/// tests/Presets.Tests.ps1 checks them).</summary>
public sealed class OneClickPicksTests
{
    private static readonly FolderSourceFiles Files = new(Repo.Root);
    private static readonly Lazy<IReadOnlyList<Tweak>> Loaded = new(() => BuiltInCatalog.Load(new Dictionary<string, ITweakCode>()).Tweaks);
    private static Preset AkariOS() => new PresetStore(Files, Path.GetTempPath(), Path.Combine(Path.GetTempPath(), "none.json"), new MemoryLog()).Find("AkariOS")!;
    private static List<string> Ids(Preset p) => p.Entries.Select(e => e.Id).ToList();

    [Fact]
    public void The_defaults_leave_the_preset_as_it_is_but_for_the_timer_service()
    {
        var p = AkariOS();
        var d = OneClickPicks.Apply(p, new OneClickChoices());
        Assert.Equal(Ids(p).Where(i => i != OneClickPicks.Timer), Ids(d));
        Assert.Equal([OneClickPicks.Timer], d.Skip);
        Assert.Equal(Ids(p), Ids(OneClickPicks.Apply(p, new OneClickChoices { TimerResolution = true })));
    }

    [Fact]
    public void Every_id_a_pick_names_is_in_the_preset()
    {
        var all = Ids(AkariOS());
        foreach (var id in OneClickPicks.Security.Concat(OneClickPicks.Drivers).Concat(OneClickPicks.Update).Concat(OneClickPicks.BlackTheme)
                     .Concat(OneClickPicks.Taskbar).Append(OneClickPicks.DarkMode).Append(OneClickPicks.Animations).Append(OneClickPicks.OneDrive)
                     .Append(OneClickPicks.Notifications).Append(OneClickPicks.Ipv4).Append(OneClickPicks.Timer).Append(OneClickPicks.StoreApps).Append(OneClickPicks.Wallpaper))
            Assert.Contains(id, all);
        Assert.Contains(Loaded.Value, t => t.Id == OneClickPicks.UpdateMode);
        Assert.Contains(Loaded.Value, t => t.Id == OneClickPicks.BlackWallpaper);
    }

    [Fact]
    public void Update_theme_taskbar_animations_and_store_apps_change_what_they_say()
    {
        var p = AkariOS();
        var at = Ids(p).IndexOf(OneClickPicks.Update[0]);
        var s = OneClickPicks.Apply(p, new OneClickChoices { Update = "SecurityOnly", TimerResolution = true });
        Assert.Equal(("update-mode", true, (object?)"SecurityOnly", p.Entries[at].Phase), (s.Entries[at].Id, s.Entries[at].HasValue, s.Entries[at].Value, s.Entries[at].Phase));
        Assert.Equal("SecurityOnly", PresetStore.Resolve(s, Loaded.Value).Items.Single(i => i.Id == "update-mode").Value);
        var w = Ids(OneClickPicks.Apply(p, new OneClickChoices { Update = "Windows" }));
        Assert.DoesNotContain(OneClickPicks.Update[0], w);
        Assert.DoesNotContain("update-no-driver-updates", w);

        var dark = Ids(OneClickPicks.Apply(p, new OneClickChoices { Theme = "Dark" }));
        Assert.Contains(OneClickPicks.DarkMode, dark);
        Assert.DoesNotContain(dark, OneClickPicks.BlackTheme.Contains);
        Assert.DoesNotContain(OneClickPicks.DarkMode, Ids(OneClickPicks.Apply(p, new OneClickChoices { Theme = "Windows" })));
        var tb = Ids(OneClickPicks.Apply(p, new OneClickChoices { Taskbar = "Windows" }));
        Assert.DoesNotContain(tb, OneClickPicks.Taskbar.Contains);
        Assert.Contains("taskbar-disable-widgets", tb);
        var an = Ids(OneClickPicks.Apply(p, new OneClickChoices { Animations = false }));
        Assert.DoesNotContain(an, i => i.StartsWith("visual-", StringComparison.Ordinal) || i == OneClickPicks.Animations);

        var every = OneClickPicks.Apply(p, new OneClickChoices { StoreApps = "Everyday", KeepXbox = true });
        Assert.Contains("appx/Microsoft.WindowsCalculator", every.Except);
        Assert.Contains("appx/Microsoft.GamingApp", every.Except);
        Assert.DoesNotContain(OneClickPicks.StoreApps, Ids(OneClickPicks.Apply(p, new OneClickChoices { StoreApps = "None" })));
        var r = PresetStore.Resolve(every with { Entries = [new PresetEntry("appx/*", null, false, 0)], Phases = [] },
            [Tw("appx/Microsoft.WindowsCalculator", "appx"), Tw("appx/Microsoft.BingNews", "appx")]);
        Assert.Equal(["appx/Microsoft.BingNews"], r.Items.Select(i => i.Id));
    }

    [Fact]
    public void Security_and_drivers_left_as_they_are_take_the_empty_Safe_Mode_phase_away()
    {
        var p = AkariOS();
        var bare = OneClickPicks.Apply(p, new OneClickChoices { Drivers = false, Security = "Windows" });
        Assert.DoesNotContain(bare.Phases, ph => ph.Boot == "SafeMode");
        Assert.Equal(p.Phases.Count - 1, bare.Phases.Count);
        Assert.All(bare.Entries, e => Assert.InRange(e.Phase, 0, bare.Phases.Count - 1));
        var vbs = Ids(OneClickPicks.Apply(p, new OneClickChoices { Security = "Vbs" }));
        Assert.Contains(OneClickPicks.Vbs, vbs);
        Assert.DoesNotContain(vbs, OneClickPicks.Security.Contains);
    }

    [Fact]
    public void RegSkip_names_the_left_out_Tweaks_values_and_the_extras()
    {
        var x = OneClickPicks.Apply(AkariOS(), new OneClickChoices { Animations = false, Taskbar = "Windows", Notifications = false });
        var rs = OneClickPicks.RegSkip(x.Skip, Loaded.Value);
        Assert.Contains(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects|VisualFXSetting", rs);
        Assert.Contains(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer|EnableAutoTray", rs);
        Assert.Single(rs, s => s.EndsWith("|TaskbarAl", StringComparison.Ordinal));
        Assert.Single(rs, s => s.EndsWith("|MinAnimate", StringComparison.Ordinal));
        Assert.Empty(OneClickPicks.RegSkip(["no-such-id"], Loaded.Value));
    }

    [Fact]
    public void The_questions_and_their_answers()
    {
        var browsers = OneClickPicks.Browsers(Loaded.Value);
        var q = OneClickPicks.Questions(browsers, Chassis.Laptop, isHome: true);
        Assert.Equal(["Browser", "KeepEdge", "KeepOneDrive", "StoreApps", "KeepXbox", "Security", "Drivers", "Update", "Notifications", "Ipv4Only",
            "Theme", "Wallpaper", "Taskbar", "Animations", "TimerResolution"], q.Select(x => x.Key));
        Assert.Equal(1, q.Single(x => x.Key == "Drivers").Selected);
        Assert.DoesNotContain(q.Single(x => x.Key == "Update").Options, o => Equals(o.Value, "SecurityOnly"));
        Assert.Contains(OneClickPicks.Questions(browsers, Chassis.Desktop, isHome: false).Single(x => x.Key == "Update").Options, o => Equals(o.Value, "SecurityOnly"));
        var none = OneClickPicks.ToChoices(q, new Dictionary<string, int>(), Chassis.Laptop);
        Assert.Equal(new OneClickChoices { Chassis = Chassis.Laptop, Drivers = false }, none);
        var some = OneClickPicks.ToChoices(q, new Dictionary<string, int> { ["Browser"] = q[0].Options.Count - 1, ["Theme"] = 1, ["TimerResolution"] = 1 }, Chassis.Laptop);
        Assert.Equal((null, "Dark", true), (some.Browser, some.Theme, some.TimerResolution));
        Assert.Contains("- Theme: Dark mode only", OneClickPicks.Summary(q, new Dictionary<string, int> { ["Theme"] = 1 }));
        Assert.Contains("laptop", OneClickPicks.ConfirmText(none));
        Assert.DoesNotContain("Safe Mode", OneClickPicks.ConfirmText(new OneClickChoices { Security = "Windows", Drivers = false }));
    }

    private static Tweak Tw(string id, string group) => new() { Id = id, Name = id, Source = "src/Tweaks/Apps/Remove/Appx.ps1", Section = "Apps", Category = "Remove", Group = group, Kind = TweakKind.Action };
}
