using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.App.Tests;

/// <summary>Optimize › Power plan's presets (src/UI/PowerPresets.psd1, shared with the PowerShell app's
/// Get-AkariPowerPresetPlan): the data, a preset's changes, the preset in use.</summary>
public sealed class PowerPresetsTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class NoNav : IShellNavigator
    {
        public void Open(string key) { }
    }

    [Fact]
    public void Power_page_shows_the_plan_tiles_above_the_PowerShell_power_cards()
    {
        var t = _h.Make(new EmbeddedSourceFiles());
        var page = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav());
        page.OnNavigatedTo(new CatalogueQuery(CataloguePageViewModel.PowerPlanKey));

        Assert.True(page.HasPresets);
        Assert.NotNull(page.Presets);
        Assert.Equal(["AkariOS", "Balanced", "Battery saver"],
            page.Presets!.Items.Select(i => i.Name));
        Assert.All(page.Presets!.Items, i => Assert.Equal("Use this preset", i.FootText));
        var ids = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("power-ultimate-plan", ids);
        Assert.Contains("power-processor-max", ids);
        Assert.Contains("power-throttling-off", ids);

        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Customize/Explorer"));
        Assert.False(page.HasPresets);
        Assert.Null(page.Presets);
    }

    private static PowerChoice C(string id, object? current, bool read = true) => new(id, "100", "Default", current, read);

    private static readonly PowerPreset Ako = new("AkariOS", "", "zap", "Recommended", new Dictionary<string, string>());
    private static readonly PowerPreset Bal = new("Balanced", "", "gauge", "Default", new Dictionary<string, string>());
    private static readonly PowerPreset Low = new("Low", "", "power", "Default", new Dictionary<string, string> { ["min"] = "5" });

    [Fact]
    public void The_data_gives_every_Choice_of_the_page_one_of_its_values()
    {
        var t = _h.Make(new EmbeddedSourceFiles());
        Assert.Equal("Optimize/Power plan", PowerPresets.Page);
        Assert.Equal(["AkariOS", "Balanced", "Battery saver"], PowerPresets.All.Select(p => p.Name));
        var page = t.Engine.Loaded.Tweaks.Where(x => Catalogue.Key(x.Section, x.Category) == Catalogue.Prefix + PowerPresets.Page).ToList();
        Assert.Equal(44, page.Count(x => x.Kind == TweakKind.Choice));
        foreach (var p in PowerPresets.All)
        {
            Assert.Contains(p.All, new[] { "Recommended", "Default" });
            foreach (var (id, v) in p.Values)
                Assert.True(page.FirstOrDefault(x => x.Id == id) is { } tw && tw.Choices.Count(c => $"{c.Value}" == v) == 1, $"{p.Name}: {id}={v}");
        }
    }

    [Fact]
    public void A_preset_changes_only_what_is_not_on_its_value()
    {
        string Text(IEnumerable<PowerChange> x) => string.Join(",", x.Select(c => $"{c.Id}:{c.Mode}:{c.Value}"));
        // as the PowerShell app's Pester test words them
        Assert.Equal("min:Apply:5", Text(PowerPresets.Plan(Low, [C("min", "100"), C("max", "Default")])));
        Assert.Equal("max:Apply:", Text(PowerPresets.Plan(Ako, [C("min", "100"), C("max", null, read: false)])));
        Assert.Equal("min:Revert:", Text(PowerPresets.Plan(Bal, [C("min", "5"), C("max", "Default")])));
    }

    [Fact]
    public void The_preset_in_use_needs_every_Choice_read()
    {
        IReadOnlyList<PowerPreset> all = [Ako, Bal, Low];
        Assert.Equal("Low", PowerPresets.Active(all, [C("min", "5"), C("max", "Default")]));
        Assert.Equal("Balanced", PowerPresets.Active(all, [C("min", "Default"), C("max", "Default")]));
        Assert.Equal("", PowerPresets.Active(all, [C("min", "0"), C("max", "Default")]));
        Assert.Equal("", PowerPresets.Active(all, [C("min", "100"), C("max", "100", read: false)]));
    }
}
