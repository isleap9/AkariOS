using AkariOS.App.ViewModels;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;

namespace AkariOS.App.Tests;

/// <summary>Install AkariOS (Steps.ps1; the WPF app's InstallPage): the two One-click choices, the shared browser row,
/// their confirmation and Customize screen, the restore point and the preset handed to the console.</summary>
public sealed class InstallTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    // the fixtures and the AkariOS preset
    private AppTest Make() => _h.Make(AppHarness.Fixtures()
        .Add("src/Presets/AkariOS.json", """{ "Name": "AkariOS", "Description": "The setup", "Tweaks": [ "fix-plain", { "fix-pick": 3 } ] }"""));

    private static List<string> Ids(Preset p) => p.Entries.Select(e => e.Id).ToList();

    private static OneClickOptionRow Row(InstallViewModel vm, string key) =>
        vm.CustomSections.SelectMany(s => s.Rows).Single(r => r.Key == key);

    [Fact]
    public void Chooser_explains_both_one_click_setups()
    {
        var t = Make();
        var i = t.Install;
        Assert.Equal(InstallViewModel.Phases.Count, i.PhaseList.Count);
        Assert.Equal(InstallViewModel.LitePhases.Count, i.LitePhaseList.Count);
        Assert.Contains("browser", i.Subheading);
        Assert.Contains("Win32PrioritySeparation", InstallViewModel.LiteWarning);
    }

    [Fact]
    public async Task Missing_preset_says_so()
    {
        var t = _h.Make(AppHarness.Fixtures());
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Contains("AkariOS preset is missing", t.Dialogs.Asked[^1]);
        await t.Install.StartOneClickAsync(OneClickTier.Lite);
        Assert.Contains("AkariOS Lite preset is missing", t.Dialogs.Asked[^1]);
        Assert.Empty(t.OneClicks);
    }

    [Fact]
    public async Task Standard_makes_the_restore_point_and_hands_the_preset_over()
    {
        var t = Make();
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Contains("Undo (Settings > Recovery) puts settings back", t.Dialogs.Asked[^1]);
        Assert.Empty(t.OneClicks);
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Equal("AkariOS", Assert.Single(t.OneClicks).Name);
        Assert.Single(t.Points.Points);
        Assert.False(t.Shell.IsBusy);
    }

    [Fact]
    public async Task Standard_uses_the_recommended_picks_after_one_confirmation()
    {
        var t = _h.Make();
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Empty(t.Steps);
        var asked = Assert.Single(t.Dialogs.Asked);
        Assert.Contains("Install Helium and remove Microsoft Edge", asked);
        Assert.Contains("Undo (Settings > Recovery) puts settings back", asked);
        var desktop = Assert.Single(t.OneClicks);
        Assert.Contains("install-helium", Ids(desktop));
        Assert.Contains("power-ultimate-plan", Ids(desktop));
        Assert.Contains("remove-edge", Ids(desktop));
        Assert.DoesNotContain("performance-timer-resolution", Ids(desktop));
        Assert.Contains("performance-timer-resolution", desktop.Skip);
    }

    [Fact]
    public async Task Lite_uses_the_recommended_picks_and_hands_the_lite_preset_over()
    {
        var t = _h.Make();
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Lite);
        Assert.Empty(t.Steps);
        var asked = Assert.Single(t.Dialogs.Asked);
        Assert.Contains("Install Helium and remove Microsoft Edge (WebView2 stays)", asked);
        Assert.Contains("Win32PrioritySeparation is set to 0x26", asked);

        var preset = Assert.Single(t.OneClicks);
        Assert.Equal("AkariOS Lite", preset.Name);
        Assert.Contains("install-helium", Ids(preset));
        Assert.DoesNotContain("install-google-chrome", Ids(preset));
        Assert.Contains("install-7-zip", Ids(preset));
        Assert.Contains("remove-edge", Ids(preset));
        Assert.DoesNotContain("remove-webview2", Ids(preset));
        Assert.Contains("win32-priority-separation", Ids(preset));
        Assert.Contains("power-ultimate-plan", Ids(preset));
        Assert.DoesNotContain("lite-power-ultimate", Ids(preset));
        Assert.Contains("lite-usb-suspend", Ids(preset));
        Assert.Contains("lite-privacy", Ids(preset));
        Assert.Contains("appx/Microsoft.WindowsCalculator", Ids(preset));
        Assert.Single(t.Points.Points);
        Assert.False(t.Shell.IsBusy);
    }

    [Fact]
    public async Task Lite_on_a_laptop_leaves_out_the_power_plan_and_its_question()
    {
        var t = _h.Make(chassis: Chassis.Laptop);
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Lite);
        Assert.Empty(t.Steps);
        t.Install.OpenCustomize(OneClickTier.Lite);
        Assert.DoesNotContain(t.Install.CustomSections.SelectMany(s => s.Rows), r => r.Key == "PowerUltimate");
        var preset = Assert.Single(t.OneClicks);
        Assert.DoesNotContain("power-ultimate-plan", Ids(preset));
    }

    [Fact]
    public async Task Lite_cancel_launches_nothing()
    {
        var c = _h.Make();
        await c.Install.StartOneClickAsync(OneClickTier.Lite);
        Assert.Empty(c.OneClicks);
        Assert.Single(c.Dialogs.Asked);
        Assert.Contains("Install Helium", c.Dialogs.Asked[0]);
    }

    [Fact]
    public async Task Browser_row_offers_four_browsers_and_applies_the_pick_to_both()
    {
        var t = _h.Make();
        Assert.Equal(["Helium", "Google Chrome", "Brave", "Firefox"], t.Install.BrowserOptions.Select(o => o.Label));
        Assert.All(t.Install.BrowserOptions, o => Assert.True(o.HasIcon));
        Assert.True(t.Install.BrowserOptions[0].IsSelected);

        var firefox = t.Install.BrowserOptions.Single(o => o.Id == "install-firefox");
        firefox.IsSelected = true;
        Assert.False(t.Install.BrowserOptions[0].IsSelected);

        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        var standard = Ids(Assert.Single(t.OneClicks));
        Assert.Contains("install-firefox", standard);
        Assert.DoesNotContain("install-helium", standard);

        t.OneClicks.Clear();
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Lite);
        var lite = Ids(Assert.Single(t.OneClicks));
        Assert.Contains("install-firefox", lite);
        Assert.DoesNotContain("install-google-chrome", lite);
        Assert.Contains("Install Firefox and remove Microsoft Edge", t.Dialogs.Asked[^1]);
    }

    [Fact]
    public void Customize_lists_the_picks_in_groups_with_one_selected_each()
    {
        var t = _h.Make();
        t.Install.OpenCustomize(OneClickTier.Standard);
        Assert.True(t.Install.IsCustomizing);
        Assert.False(t.Install.IsChoosing);
        Assert.Equal("Customize One-click Standard", t.Install.CustomTitle);
        Assert.Equal(["Apps", "Security and drivers", "Windows", "Look and feel", "Extras"],
            t.Install.CustomSections.Select(s => s.Title));
        var standardRows = t.Install.CustomSections.SelectMany(s => s.Rows).ToList();
        Assert.Contains(standardRows, r => r.Key == "KeepEdge");
        Assert.Contains(standardRows, r => r.Key == "Security");
        Assert.All(standardRows, r => Assert.Single(r.Options, o => o.IsSelected));

        t.Install.OpenCustomize(OneClickTier.Lite);
        Assert.Equal("Customize One-click Lite", t.Install.CustomTitle);
        Assert.Equal(["Apps", "Privacy", "Interface", "System", "Cleanup"],
            t.Install.CustomSections.Select(s => s.Title));
        var liteRows = t.Install.CustomSections.SelectMany(s => s.Rows).ToList();
        Assert.Contains(liteRows, r => r.Key == "Location");
        Assert.Contains(liteRows, r => r.Key == "Priority");
        Assert.All(liteRows, r => Assert.Single(r.Options, o => o.IsSelected));
    }

    [Fact]
    public async Task Customize_changes_are_used_by_the_start_and_reset_returns_recommended()
    {
        var t = _h.Make();
        t.Install.OpenCustomize(OneClickTier.Standard);
        var edge = Row(t.Install, "KeepEdge");
        var keep = edge.Options.Single(o => o.Label == "Keep Microsoft Edge");
        keep.IsSelected = true;
        Assert.False(edge.Options[0].IsSelected);
        t.Install.BrowserOptions.Single(o => o.Id == "install-firefox").IsSelected = true;

        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Standard);
        Assert.Empty(t.Steps);
        var asked = t.Dialogs.Asked[^1];
        Assert.Contains("Install Firefox and keep Microsoft Edge", asked);
        var custom = Assert.Single(t.OneClicks);
        Assert.DoesNotContain("remove-edge", Ids(custom));
        Assert.Contains("install-firefox", Ids(custom));

        t.Install.ResetToRecommended();
        Assert.True(t.Install.BrowserOptions.Single(o => o.Id == "install-helium").IsSelected);
        Assert.False(t.Install.BrowserOptions.Single(o => o.Id == "install-firefox").IsSelected);
        var edgeAfter = Row(t.Install, "KeepEdge");
        Assert.True(edgeAfter.Options[0].IsSelected);
        Assert.False(edgeAfter.Options[1].IsSelected);
        t.Install.BackToChooser();
        Assert.False(t.Install.IsCustomizing);
        Assert.True(t.Install.IsChoosing);
        Assert.Contains("Choose how much AkariOS does", t.Install.Subheading);
    }

    [Fact]
    public async Task Customize_Lite_change_is_used_and_lite_runs_without_popups()
    {
        var t = _h.Make();
        t.Install.OpenCustomize(OneClickTier.Lite);
        var webview = Row(t.Install, "WebView2");
        webview.Options.Single(o => o.Label.StartsWith("Remove WebView2", StringComparison.Ordinal)).IsSelected = true;
        t.Dialogs.Answers.Enqueue("Start One-click");
        await t.Install.StartOneClickAsync(OneClickTier.Lite);
        Assert.Empty(t.Steps);
        Assert.Contains("remove Microsoft Edge and WebView2", t.Dialogs.Asked[^1]);
        Assert.Contains("remove-webview2", Ids(Assert.Single(t.OneClicks)));
    }

    [Fact]
    public void Lite_picks_choose_or_leave_out_each_script_part()
    {
        var t = _h.Make();
        var preset = t.Engine.Presets.Find(OneClickPicks.LitePreset)!;

        // Firefox + remove WebView2 too
        var firefox = Ids(OneClickPicks.ApplyLite(preset, new LiteChoices { Browser = "install-firefox", RemoveWebView2 = true }));
        Assert.Contains("install-firefox", firefox);
        Assert.DoesNotContain("install-google-chrome", firefox);
        Assert.Contains("remove-edge", firefox);
        Assert.Contains("remove-webview2", firefox);
        Assert.True(firefox.IndexOf("remove-webview2") > firefox.IndexOf("remove-edge"));

        // No browser: no browser install, Edge and WebView2 stay; no apps and no Xbox
        var none = Ids(OneClickPicks.ApplyLite(preset, new LiteChoices
        {
            Browser = null, RemoveWebView2 = true, RemoveApps = false, RemoveXbox = false,
        }));
        Assert.DoesNotContain(none, id => OneClickPicks.Browsers(t.Engine.Loaded.Tweaks).Any(b => b.Id == id));
        Assert.DoesNotContain("remove-edge", none);
        Assert.DoesNotContain("remove-webview2", none);
        Assert.DoesNotContain(none, id => id.StartsWith("appx/", StringComparison.Ordinal));
        Assert.DoesNotContain("lite-xbox", none);
        Assert.DoesNotContain("lite-xbox-services", none);
        Assert.DoesNotContain("lite-xbox-tasks", none);

        // Microsoft Edge as browser: Edge and WebView2 stay
        var edge = Ids(OneClickPicks.ApplyLite(preset, new LiteChoices { Browser = "install-microsoft-edge" }));
        Assert.Contains("install-microsoft-edge", edge);
        Assert.DoesNotContain("remove-edge", edge);
        Assert.DoesNotContain("remove-webview2", edge);

        // every asked part off: only the script's unasked steps remain
        var off = Ids(OneClickPicks.ApplyLite(preset, new LiteChoices
        {
            Browser = null, Install7Zip = false, RemoveApps = false, RemoveXbox = false, RemoveOneDrive = false,
            Location = false, AppPermissions = false, BackgroundApps = false, ClipboardHistory = false, DefenderSamples = false,
            DarkTheme = false, Transparency = false, ShowFiles = false, ExplorerThisPc = false, ClassicContextMenu = false,
            CleanTaskbar = false, MouseKeys = false, SharedAccess = false, PowerUltimate = false, UsbSuspend = false,
            Hibernate = false, ChangePriority = false, BitLocker = false, MemoryCompression = false, CleanTemp = false,
            ReservedStorage = false, DiskCleanup = false,
        }));
        Assert.DoesNotContain("install-7-zip", off);
        Assert.DoesNotContain("power-ultimate-plan", off);
        Assert.DoesNotContain("win32-priority-separation", off);
        Assert.DoesNotContain("remove-onedrive", off);
        Assert.DoesNotContain("remove-edge", off);
        Assert.Equal(["install-vcredist", "lite-privacy", "lite-ads", "lite-system", "lite-services", "lite-tasks"], off);
    }

    [Fact]
    public void The_real_Lite_preset_names_only_known_Tweaks()
    {
        var t = _h.Make();
        var preset = t.Engine.Presets.Find(OneClickPicks.LitePreset);
        Assert.NotNull(preset);
        var resolved = PresetStore.Resolve(preset!, t.Engine.Loaded.Tweaks);
        Assert.Empty(resolved.Unknown);
        Assert.NotEmpty(resolved.Items);
        foreach (var id in new[]
        {
            "install-7-zip", "install-vcredist", "appx/Microsoft.Edge.GameAssist", "appx/Microsoft.GamingServices",
            "lite-xbox", "lite-xbox-services", "lite-xbox-tasks", "remove-onedrive", "lite-onedrive-policy",
            "lite-privacy", "lite-location", "lite-app-permissions", "lite-background-apps", "lite-clipboard-history",
            "lite-defender-samples", "lite-ads", "lite-dark-theme", "lite-transparency", "lite-show-files",
            "lite-explorer-this-pc", "lite-classic-context-menu", "lite-clean-taskbar", "lite-mouse-keys",
            "lite-system", "lite-services", "lite-sharedaccess", "lite-tasks", "power-ultimate-plan",
            "lite-usb-suspend", "power-hibernate-off", "win32-priority-separation", "lite-bitlocker-prevent",
            "performance-bitlocker-off", "disable-memory-compression", "lite-clean-temp", "lite-reserved-storage",
            "lite-disk-cleanup", "remove-edge",
        })
            Assert.Contains(resolved.Items, i => i.Id == id);
        // every Lite Tweak with code behind it has its class in the app's catalog
        foreach (var id in new[]
        {
            "lite-location", "lite-defender-samples", "lite-services", "lite-xbox-services", "lite-sharedaccess",
            "lite-tasks", "lite-xbox-tasks", "lite-usb-suspend", "lite-disk-cleanup", "lite-clean-temp", "lite-reserved-storage",
        })
        {
            Assert.NotNull(t.Engine.Find(id));
            Assert.True(AkariOS.Catalog.CatalogAssembly.Codes.ContainsKey(id), id);
        }
    }
}
