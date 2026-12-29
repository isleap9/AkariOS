using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.App.Tests;

/// <summary>The Quick toggles page on src/UI/QuickToggles.psd1.</summary>
public sealed class QuickTogglesTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class Opened : IShellNavigator
    {
        public List<string> Keys { get; } = [];
        public List<string> Tweaks { get; } = [];
        public void Open(string key) => Keys.Add(key);
        public void OpenTweak(Tweak tweak) => Tweaks.Add(tweak.Id);
    }

    [Fact]
    public void Every_id_is_a_toggle_listed_once()
    {
        var t = _h.Make();
        var ids = QuickTogglesViewModel.Read(new EmbeddedSourceFiles()).SelectMany(g => g.Ids).ToList();
        Assert.Equal(ids.Distinct(), ids);
        Assert.All(ids, id => Assert.Equal(TweakKind.Toggle, t.Engine.Loaded.Find(id)?.Kind));
    }

    [Fact]
    public void The_panels_count_what_is_on_and_a_row_opens_its_card()
    {
        var t = _h.Make();
        var nav = new Opened();
        var vm = new QuickTogglesViewModel(t.Catalogue, nav);
        vm.OnNavigatedTo(null);
        var desktop = vm.Right.Single(g => g.Name == "Desktop");
        var clipboard = desktop.Cards.Single(c => c.Id == "input-clipboard-history");
        var before = desktop.Cards.Count(c => c.IsOn);
        Assert.Equal($"{before} of {desktop.Cards.Count} on", desktop.CountText);
        clipboard.IsOn = true;
        Assert.Equal((TweakState.Optimized, $"{before + 1} of {desktop.Cards.Count} on"), (clipboard.State, desktop.CountText));
        clipboard.IsOn = false;
        Assert.Equal((TweakState.Default, $"{before} of {desktop.Cards.Count} on"), (clipboard.State, desktop.CountText));
        // the same card as on its own page
        Assert.Same(t.Catalogue.Card(clipboard.Tweak), clipboard);
        vm.OpenCard(clipboard);
        Assert.Equal(["input-clipboard-history"], nav.Tweaks);
        vm.OnNavigatedFrom();
    }

    [Fact]
    public void The_connection_toggles_ask_first()
    {
        var t = _h.Make();
        var connections = QuickTogglesViewModel.Read(new EmbeddedSourceFiles()).Single(g => g.Name == "Connections");
        Assert.All(connections.Ids, id => Assert.False(string.IsNullOrEmpty(Selection.ConfirmText(t.Engine.Loaded.Find(id)!, Selection.Optimized, null))));
    }
}
