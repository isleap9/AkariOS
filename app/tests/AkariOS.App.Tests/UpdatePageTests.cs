using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Sources;

namespace AkariOS.App.Tests;

/// <summary>Optimize &gt; Updates: the PowerShell app's Windows Update groups and tweak cards (no WinMint catalog override).</summary>
public sealed class UpdatePageTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class NoNav : IShellNavigator
    {
        public void Open(string key) { }
    }

    [Fact]
    public void Windows_Update_is_the_first_titled_section_with_the_PowerShell_tweak_cards()
    {
        var t = _h.Make(new EmbeddedSourceFiles());
        var page = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav());
        page.OnNavigatedTo(new CatalogueQuery(CataloguePageViewModel.UpdatesKey));

        var first = page.Groups[0];
        Assert.Equal("Windows Update", first.Title);
        Assert.Equal("update-mode", first.Cards[0].Id);
        // Remaining AkariOS extras stay in their own titled sections, not an untitled list.
        Assert.DoesNotContain(page.Groups, g => !g.HasTitle);
        var ids = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("update-block-logitech-assistant", ids);
        Assert.Contains("update-no-driver-updates", ids);
        Assert.Contains("update-store-auto-update", ids);
    }

}
