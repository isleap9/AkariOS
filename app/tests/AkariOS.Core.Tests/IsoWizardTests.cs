using AkariOS.Core.Iso;
using AkariOS.Core.Catalog;
using AkariOS.Core.Presets;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using static AkariOS.Core.Tests.IsoBuildOracleTests;

namespace AkariOS.Core.Tests;

/// <summary>The ISO Builder wizard's modes and removal groups (batch I4, native only): the data, the AkariOS bake, the
/// first sign-in, and a build from groups instead of zISO's always-on data.</summary>
public sealed class IsoWizardTests
{
    private static readonly FolderSourceFiles Files = new(Repo.Root);

    private static readonly Lazy<IReadOnlyList<Tweak>> Loaded =
        new(() => BuiltInCatalog.Load(new Dictionary<string, ITweakCode>()).Tweaks);

    private static Preset AkariOSPreset() => new PresetStore(Files, Path.GetTempPath(), Path.Combine(Path.GetTempPath(), "none.json"), new MemoryLog())
        .Find(IsoWizard.Preset)!;

    [Fact]
    public void Reads_the_modes_and_their_groups()
    {
        var groups = IsoWizard.Groups(Files);
        var modes = IsoWizard.Modes(Files);
        Assert.Equal(["AkariOS", "Lite", "Minimal"], modes.Select(m => m.Id));
        Assert.Equal([true, false, false], modes.Select(m => m.AkariOS));
        Assert.Equal([false, false, true], modes.Select(m => m.Minimal));
        Assert.Equal(["Recommended", "Update-safe", "For test VMs only"], modes.Select(m => m.Tag));
        // Tiny11 Builder's default: the smallest ISO
        Assert.All(modes, m => Assert.Equal(IsoCompression.Recovery, m.Settings.Compression));
        // only Minimal prunes the component store (Tiny11 Core)
        Assert.Equal(["Minimal"], modes.Where(m => IsoWizard.Picked(m.Groups, groups).Any(g => g.PruneComponentStore)).Select(m => m.Id));
        // every mode's groups exist, both skip the hardware checks
        Assert.All(modes, m => Assert.Equal(m.Groups.Count, IsoWizard.Picked(m.Groups, groups).Count));
        Assert.All(modes, m => Assert.Contains("SkipHardwareChecks", m.Groups));
        Assert.Equal(groups.Select(g => g.Order).Order(), groups.Select(g => g.Order));
        Assert.All(groups, g => Assert.False(string.IsNullOrEmpty(g.Name) || string.IsNullOrEmpty(g.Description)));
        // rows name a hive the build loads
        Assert.All(groups.SelectMany(g => g.Registry.Concat(g.Boot)), r => IsoData.Rows([r], IsoData.HiveRoot));
        Assert.Throws<IsoException>(() => IsoWizard.Picked(["Nope"], groups));
    }

    [Fact]
    public void Lite_and_minimal_are_tiny11_and_tiny11_core()
    {
        var groups = IsoWizard.Groups(Files);
        var modes = IsoWizard.Modes(Files).ToDictionary(m => m.Id);
        IReadOnlyList<string> Apps(string mode) => [.. IsoWizard.Picked(modes[mode].Groups, groups).SelectMany(g => g.Apps)];
        // Tiny11 removes Paint, Camera and Terminal; Core keeps them
        Assert.Contains("Microsoft.WindowsTerminal", Apps("Lite"));
        Assert.DoesNotContain("Microsoft.WindowsTerminal", Apps("Minimal"));
        Assert.Contains("Microsoft.XboxGamingOverlay", Apps("Minimal"));
        // both remove Edge with WebView2; AkariOS keeps WebView2
        Assert.Contains("EdgeWebView", modes["Lite"].Groups);
        Assert.Contains("EdgeWebView", modes["Minimal"].Groups);
        Assert.DoesNotContain("EdgeWebView", modes["AkariOS"].Groups);
        var edge = groups.Single(g => g.Id == "EdgeWebView");
        Assert.Contains(@"Program Files (x86)\Microsoft\EdgeWebView", edge.Remove);
        Assert.Contains(@"Windows\WinSxS\*microsoft-edge-webview*", edge.Remove);
        // reserved storage: the key Microsoft documents
        Assert.Equal(@"SOFTWARE\Microsoft\Windows\CurrentVersion\ReserveManager", groups.Single(g => g.Id == "ReservedStorage").Registry.Single().Get("Path"));
    }

    [Theory]
    [InlineData("Manifests", true)]
    [InlineData("Catalogs", true)]
    [InlineData("amd64_microsoft.windows.common-controls_6595b64144ccf1df_6.0.26100.1_none_1", true)]
    [InlineData("amd64_microsoft.windows.gdiplus_6595b64144ccf1df_1.1.26100.1_none_1", true)]
    [InlineData("amd64_microsoft-windows-servicingstack_31bf3856ad364e35_10.0.26100.1_none_1", true)]
    [InlineData("amd64_microsoft-windows-s..stack-msg.resources_31bf3856ad364e35_10.0.26100.1_en-us_1", true)]
    [InlineData("x86_microsoft.vc90.crt_1fc8b3b9a1e18e3b_9.0.30729.9635_none_1", true)]
    [InlineData("amd64_microsoft-windows-notepad_31bf3856ad364e35_10.0.26100.1_none_1", false)]
    [InlineData("amd64_microsoft-edge-webview_31bf3856ad364e35_10.0.26100.1_none_1", false)]
    public void Prunes_the_component_store_but_its_metadata_and_runtimes(string folder, bool keep) =>
        Assert.Equal(keep, IsoWizard.KeepInComponentStore(folder));

    private static readonly string[] StoreFiles =
    [
        @"Windows\WinSxS\Manifests\a.manifest",
        @"Windows\WinSxS\amd64_microsoft.windows.common-controls_6595b64144ccf1df_6.0_none_1\comctl32.dll",
        @"Windows\WinSxS\amd64_microsoft.windows.gdiplus_6595b64144ccf1df_1.1_none_1\gdiplus.dll",
        @"Windows\WinSxS\amd64_microsoft-windows-servicingstack_31bf3856ad364e35_10.0_none_1\a.dll",
        @"Windows\WinSxS\amd64_microsoft-windows-notepad_31bf3856ad364e35_10.0_none_1\notepad.exe",
        @"Windows\System32\Recovery\winre.wim",
    ];

    [Fact]
    public void The_akarios_modes_app_pick_is_the_akarios_presets()
    {
        // the preset removes the appx Group's non-keep Entries ("appx/*"); the mode's group expands to the same names
        var preset = AkariOSPreset();
        Assert.Contains(preset.Entries, e => e.Id == "appx/*");
        var mode = IsoWizard.Modes(Files).Single(m => m.Id == "AkariOS");
        var groups = IsoWizard.Picked(mode.Groups, IsoWizard.Groups(Files));
        var tweaks = Loaded.Value.Select(t => (t.Id, (string?)t.Risk.ToString(), t.Keep)).ToList();
        var resolved = PresetStore.Resolve(preset, Loaded.Value).Items.Where(i => i.Id.StartsWith("appx/", StringComparison.Ordinal)).Select(i => i.Id[5..]);
        var patterns = IsoWizard.AppPatterns(groups.Where(g => g.Apps.Any(a => a.StartsWith("appx:", StringComparison.Ordinal))), tweaks);
        Assert.Equal(resolved.Order(StringComparer.Ordinal), patterns.Order(StringComparer.Ordinal));
        Assert.NotEmpty(patterns);
    }

    [Fact]
    public void Expands_the_appx_tokens_and_keeps_other_patterns()
    {
        (string, string?, bool)[] tweaks = [("appx/A", "Safe", false), ("appx/B", "Caution", false), ("appx/C", "Safe", true), ("other", "Safe", false)];
        IsoGroup G(params string[] apps) => new("g", "g", "", "Apps", "Safe", 0, apps, [], [], [], [], [], [], []);
        Assert.Equal(["A"], IsoWizard.AppPatterns([G("appx:Safe")], tweaks));
        Assert.Equal(["A", "B"], IsoWizard.AppPatterns([G("appx:AkariOS")], tweaks));
        Assert.Equal(["A", "B", "Edge*"], IsoWizard.AppPatterns([G("appx:Safe", "appx:AkariOS"), G("Edge*", "a")], tweaks));
    }

    [Theory]
    [InlineData(@"HKLM:\SOFTWARE\Policies\X", @"HKLM:\AkariIso_SOFTWARE\Policies\X")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Services\X", @"HKLM:\AkariIso_SYSTEM\ControlSet001\Services\X")]
    [InlineData(@"HKLM:\SYSTEM\Setup", @"HKLM:\AkariIso_SYSTEM\Setup")]
    [InlineData(@"HKCU:\Control Panel\Mouse", @"HKLM:\AkariIso_NTUSER\Control Panel\Mouse")]
    [InlineData(@"Registry::HKEY_USERS\.DEFAULT\Control Panel\Keyboard", @"HKLM:\AkariIso_DEFAULT\Control Panel\Keyboard")]
    [InlineData(@"HKEY_CLASSES_ROOT\Directory", @"HKLM:\AkariIso_SOFTWARE\Classes\Directory")]
    [InlineData(@"HKCU:\Software\Classes\CLSID\{x}", null)]
    [InlineData(@"HKLM:\HARDWARE\X", null)]
    [InlineData(@"Registry::HKEY_USERS\S-1-5-21-1\X", null)]
    [InlineData("not a path", null)]
    public void Puts_a_tweaks_path_in_the_image_or_nowhere(string path, string? expected) => Assert.Equal(expected, IsoWizard.ImagePath(path));

    [Fact]
    public void Bakes_the_akarios_presets_registry_only_tweaks_and_leaves_the_rest_for_the_first_sign_in()
    {
        var bake = IsoWizard.Bake(AkariOSPreset(), Loaded.Value, 26100);
        Assert.NotEmpty(bake.InImage);
        Assert.All(bake.InImage, i =>
        {
            Assert.Empty(i.Tweak.Blocks);
            Assert.False(i.Tweak.SafeMode);
            Assert.Null(i.Tweak.EntryKind);
            Assert.All(i.Tweak.Registry!, r => Assert.NotNull(IsoWizard.ImagePath(r.Path)));
            if (i.Tweak.Kind == TweakKind.Choice) Assert.NotNull(i.Value);
        });
        // script blocks, Safe Mode, installs and removals run at the first sign-in
        Assert.Contains("oneclick-ddu-prepare", bake.Later);
        Assert.Contains("security-defender-settings", bake.Later);
        Assert.Contains(bake.Later, id => id.StartsWith("appx/", StringComparison.Ordinal));
        // everything the preset names is in one list or the other
        var all = PresetStore.Resolve(AkariOSPreset(), Loaded.Value).Items.Select(i => i.Id);
        Assert.Equal(all.Order(StringComparer.Ordinal), bake.InImage.Select(i => i.Tweak.Id).Concat(bake.Later).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Bakes_by_the_images_windows()
    {
        var t = Toggle("t-win10", [Row(@"HKLM:\SOFTWARE\X", "A")]) ;
        var win10 = new Tweak { Id = "w10", Name = "w10", Section = "S", Category = "C", Source = "s", Requires = ["Win10"], Registry = t.Registry };
        var laptop = new Tweak { Id = "lap", Name = "lap", Section = "S", Category = "C", Source = "s", Requires = ["Laptop"], Registry = t.Registry };
        var preset = new Preset("p", "", [new("w10", null, false, 0), new("lap", null, false, 0)], [], "", true);
        Assert.Equal(["lap"], IsoWizard.Bake(preset, [win10, laptop], 19045).Later);
        Assert.Equal(["w10", "lap"], IsoWizard.Bake(preset, [win10, laptop], 26100).Later);
    }

    // ---- the build

    private static RegistryRow Row(string path, string name, object? value = null) =>
        new(path, name, "DWord", value ?? 1, OsValue.Both(null), false);

    private static Tweak Toggle(string id, IReadOnlyList<RegistryRow> rows) =>
        new() { Id = id, Name = id, Section = "Optimize", Category = "Test", Source = "test", Registry = rows };

    [Fact]
    public void A_build_without_settings_groups_has_no_settings_files_or_boot_steps()
    {
        foreach (var c in new[] { new IsoChoices { Groups = [] }, new IsoChoices() })
        {
            var steps = IsoPlan.Steps(c, []).Select(x => x.Id).ToList();
            Assert.DoesNotContain("Registry", steps);
            Assert.DoesNotContain("Files", steps);
            Assert.DoesNotContain("Boot", steps);
            Assert.DoesNotContain("Bake", steps);
            Assert.DoesNotContain("Prune", steps);
        }
    }

    [Fact]
    public void A_wizard_build_cleans_the_component_store_before_removing_features()
    {
        var groups = IsoWizard.Picked(["Tiny11Features", "OneDrive"], IsoWizard.Groups(Files));
        var steps = IsoPlan.Steps(new IsoChoices { Groups = ["Tiny11Features", "OneDrive"], AppPatterns = ["Microsoft.BingNews"] }, groups)
            .Select(x => x.Id).ToList();
        Assert.Equal(["Adk", "Mount", "Apps", "NetFx3", "Cleanup", "Features", "Registry", "Files", "Commit", "Compress", "Iso", "Tidy"], steps);
        // the user's own features too
        var own = IsoPlan.Steps(new IsoChoices { Features = ["Recall"] }).Select(x => x.Id).ToList();
        Assert.True(own.IndexOf("Cleanup") < own.IndexOf("Features"));
    }

    [Fact]
    public void Leaves_the_first_sign_in_out_without_the_exe()
    {
        var steps = IsoPlan.Steps(new IsoChoices { Groups = [], FirstSignIn = true }, []).Select(x => x.Id);
        Assert.DoesNotContain("Bake", steps);
        steps = IsoPlan.Steps(new IsoChoices { Groups = [], FirstSignIn = true, AkariExe = "x.exe" }, []).Select(x => x.Id).ToList();
        Assert.Contains("Bake", steps);
        Assert.True(steps.ToList().IndexOf("Bake") < steps.ToList().IndexOf("Commit"));
    }
}
