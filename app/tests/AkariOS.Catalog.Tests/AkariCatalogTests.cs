using AkariOS.Catalog;
using AkariOS.Core.Settings;
using Xunit;

namespace AkariOS.Catalog.Tests;

public sealed class AkariCatalogTests
{
    [Fact]
    public void AkariCatalog_builds_a_valid_catalog_from_the_Tweaks()
    {
        using var h = new TweakHarness();
        AkariCatalog.Configure(h.Engine);

        var settings = AkariCatalog.Settings;
        Assert.True(settings.Count > 300);
        Assert.NotNull(AkariCatalog.Manifest.FindSection("optimize"));
        Assert.NotNull(AkariCatalog.Manifest.FindSection("customize"));
        var optimize = AkariCatalog.Manifest.FindSection("optimize")!;
        Assert.Equal(
            ["Privacy & Security", "Power", "Gaming & Performance", "Updates", "Notifications", "Sound"],
            optimize.Categories.Select(c => c.Name).ToArray());
        Assert.DoesNotContain("Notifications", AkariCatalog.Manifest.FindSection("customize")!.Categories.Select(c => c.Name));
        Assert.DoesNotContain("Sound", AkariCatalog.Manifest.FindSection("customize")!.Categories.Select(c => c.Name));
        var validation = SettingCatalogValidator.Validate(settings);
        Assert.True(validation.IsValid, string.Join(Environment.NewLine, validation.Errors.Select(e => e.Message)));
    }

    [Fact]
    public void AkariCatalog_exposes_toggle_choice_and_action_controls()
    {
        using var h = new TweakHarness();
        AkariCatalog.Configure(h.Engine);

        var toggle = AkariCatalog.Settings.First(s => s.Id == "display-composed-independent-flip");
        Assert.Equal(ControlKind.Toggle, toggle.Control);
        Assert.Equal(2, toggle.States.Count);

        var choice = AkariCatalog.Settings.First(s => s.Id == "update-mode");
        Assert.Equal(ControlKind.Selection, choice.Control);
        Assert.NotEmpty(choice.States);

        var action = AkariCatalog.Settings.First(s => s.KindIsAction());
        Assert.Equal(ControlKind.Action, action.Control);
    }

    [Fact]
    public void Registry_only_tweaks_are_declarative_Settings_not_bridge_entries()
    {
        using var h = new TweakHarness();
        AkariCatalog.Configure(h.Engine);

        var plain = AkariCatalog.Settings.First(s => s.Id == "display-composed-independent-flip");
        Assert.NotNull(plain.Targets);
        Assert.NotEmpty(plain.Targets);
        Assert.Null(plain.Detector);
        Assert.Null(plain.HandlerId);
        Assert.All(plain.States, state => Assert.NotEmpty(state.Set));
        Assert.DoesNotContain("display-composed-independent-flip", AkariCatalog.TweakIds);

        var coded = AkariCatalog.Settings.First(s => s.Id == "update-mode");
        Assert.NotNull(coded.HandlerId);
        Assert.NotNull(coded.Detector);
        Assert.Contains("update-mode", AkariCatalog.TweakIds);
        Assert.True(AkariCatalog.TweakIds.Count < AkariCatalog.Settings.Count);
    }
}

internal static class SettingTestExtensions
{
    public static bool KindIsAction(this Setting setting) => setting.Control == ControlKind.Action;
}
