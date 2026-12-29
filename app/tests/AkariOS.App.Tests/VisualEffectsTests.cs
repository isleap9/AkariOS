using AkariOS.App.ViewModels;
using AkariOS.Core.Data;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.App.Tests;

/// <summary>Performance Options' Visual Effects controls: Windows-style names, real checkbox state and the AkariOS
/// recommended mix (animations off; controls animating inside windows, thumbnails, translucent selection and window
/// contents while dragging on).</summary>
public sealed class VisualEffectsTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private AppTest Make() => _h.Make();

    [Fact]
    public void Visual_effect_switches_show_the_real_windows_state_and_toggle_the_right_direction()
    {
        var t = Make();
        var desktop = @"HKCU:\Control Panel\Desktop";
        t.Engine.Registry.SetValue(desktop, "UserPreferencesMask",
            new byte[] { 0x9e, 0x3e, 0x07, 0x80, 0x12, 0x00, 0x00, 0x00 }, "Binary");

        var animate = t.Card("visual-animate-controls-off");
        var menu = t.Card("visual-menu-animation-off");
        var icons = t.Card("explorer-icons-only");
        var save = t.Card("visual-save-thumbnails");
        t.Catalogue.ReadStates([animate.Tweak, menu.Tweak, icons.Tweak, save.Tweak]);

        Assert.Equal("Animate controls and elements inside windows", animate.Name);
        Assert.Equal("Fade or slide menus into view", menu.Name);
        Assert.Equal("Show thumbnails instead of icons", icons.Name);
        Assert.True(animate.IsOn);                 // checked in Windows' default mask
        Assert.Equal(SettingPill.Recommended, animate.Pill);
        Assert.True(menu.IsOn);                    // default mask has the fade/slide bit on
        Assert.Equal(SettingPill.WindowsDefault, menu.Pill); // AkariOS recommends it off
        Assert.True(icons.IsOn);                   // thumbnails on when IconsOnly is absent
        Assert.False(save.IsOn);                   // absent AlwaysHibernateThumbnails = off

        menu.IsOn = false;                         // unchecking turns the Windows effect off
        Assert.Equal((byte)0, (byte)(((byte[])t.Engine.Registry.GetValue(desktop, "UserPreferencesMask")!)[0] & 0x02));
        Assert.False(menu.IsOn);
        Assert.Equal(SettingPill.Recommended, menu.Pill);

        menu.IsOn = true;                          // checking restores the Windows default effect
        Assert.NotEqual((byte)0, (byte)(((byte[])t.Engine.Registry.GetValue(desktop, "UserPreferencesMask")!)[0] & 0x02));
        Assert.True(menu.IsOn);

        icons.IsOn = false;                        // unchecking thumbnails writes IconsOnly = 1
        Assert.Equal(1u, t.Engine.Registry.GetValue(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconsOnly"));
        Assert.False(icons.IsOn);
        icons.IsOn = true;                         // checking it puts thumbnails back on
        Assert.True(icons.IsOn);
    }

    [Fact]
    public void AkariOS_recommended_visual_effects_match_the_Performance_Options_custom_mix()
    {
        var t = Make();
        var desktop = @"HKCU:\Control Panel\Desktop";
        t.Engine.Registry.SetValue(desktop, "UserPreferencesMask",
            new byte[] { 0x9e, 0x3e, 0x07, 0x80, 0x12, 0x00, 0x00, 0x00 }, "Binary");

        var pick = t.Engine.Find("performance-visual-effects")!;
        new AkariOS.Catalog.Optimize.VisualEffects.VisualEffects().Apply(pick, t.Engine.Context, "AkariOS");

        var mask = (byte[])t.Engine.Registry.GetValue(desktop, "UserPreferencesMask")!;
        Assert.Equal(0x90, mask[0]); // menu animation, combo boxes and smooth-scroll list boxes off
        Assert.Equal(0x12, mask[1]); // tooltip animation, menu item fade and pointer shadow off
        Assert.Equal(0x03, mask[2]); // window shadows off
        Assert.Equal(0x12, mask[4]); // animate controls inside windows stays on
        Assert.Equal(1u, t.Engine.Registry.GetValue(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewAlphaSelect"));
        Assert.Equal("1", t.Engine.Registry.GetValue(desktop, "DragFullWindows"));
        Assert.Equal("2", t.Engine.Registry.GetValue(desktop, "FontSmoothing"));
        Assert.Equal(0u, t.Engine.Registry.GetValue(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconsOnly"));
        Assert.Equal("0", t.Engine.Registry.GetValue(@"HKCU:\Control Panel\Desktop\WindowMetrics", "MinAnimate"));
        Assert.Equal(0u, t.Engine.Registry.GetValue(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations"));
    }

    [Fact]
    public void One_click_reg_writes_the_mask_as_binary_and_every_visual_effect_reads_as_recommended()
    {
        var t = Make();
        var files = new FolderSourceFiles(Core.Tests.Repo.Root);
        var reg = RegReader.Parse(RegReader.Decode(files.ReadBytes("src/OneClick/reg.reg")));
        var mask = reg.Keys.SelectMany(k => k.Values).Single(v => v.Name == "UserPreferencesMask");
        Assert.Equal(RegistryValueKind.Binary, mask.Kind);
        Assert.Equal(new byte[] { 0x90, 0x12, 0x03, 0x80, 0x12, 0, 0, 0 }, mask.Raw);

        // One-click's registry file, then the preset's performance-visual-effects pick
        var ctx = t.Engine.Context;
        new AkariOS.Catalog.OneClick.Finish.ImportRegFile().Apply(t.Engine.Find("oneclick-registry")!, ctx, null);
        new AkariOS.Catalog.Optimize.VisualEffects.VisualEffects().Apply(t.Engine.Find("performance-visual-effects")!, ctx, "AkariOS");
        Assert.Equal(RegistryValueKind.Binary, t.Engine.Registry.GetKind(@"HKCU:\Control Panel\Desktop", "UserPreferencesMask"));
        Assert.Equal(0u, t.Engine.Registry.GetValue(@"HKCU:\Software\Microsoft\Windows\DWM", "AlwaysHibernateThumbnails"));
        Assert.Equal("AkariOS", new AkariOS.Catalog.Optimize.VisualEffects.VisualEffects()
            .ChoiceValue(t.Engine.Find("performance-visual-effects")!, ctx));

        var cards = t.Catalogue.Tweaks.Where(x => x.Category == "Visual effects" && x.Kind == TweakKind.Toggle)
            .Select(t.Catalogue.Card).ToList();
        t.Catalogue.ReadStates(cards.Select(c => c.Tweak));
        Assert.All(cards, c => Assert.Equal(SettingPill.Recommended, c.Pill));
        Assert.All(cards, c => Assert.Equal(c.Id is "visual-animate-controls-off" or
            "explorer-icons-only" or "visual-selection-rectangle-off" or "visual-drag-contents-off" or "visual-font-smoothing-off", c.IsOn));
    }
}
