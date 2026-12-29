using AkariOS.App.ViewModels;
using AkariOS.Catalog;
using AkariOS.Core.Settings;
using AkariOS.Core.Sources;

namespace AkariOS.App.Tests;

/// <summary>Category pages show the PowerShell app's Tweak cards, not a WinMint catalog replacement.</summary>
public sealed class CategoryPageContentTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private AppTest Make() => _h.Make(new EmbeddedSourceFiles());

    [Fact]
    public void Catalog_recommendations_name_real_states_and_actions()
    {
        foreach (var (id, state) in CatalogRecommendations.States)
        {
            var setting = BuiltInSettingsCatalog.Settings.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(setting);
            if (state.Length > 0) Assert.NotNull(setting!.StateOf(state));
            else Assert.Equal(ControlKind.Action, setting!.Control);
        }
        // One-click does not set Num Lock or clipboard history: neither is recommended in the catalog.
        Assert.False(CatalogRecommendations.IsMapped("devices-numlock-at-startup"));
        Assert.False(CatalogRecommendations.IsMapped("explorer-clipboard-history"));
        Assert.Equal("on", CatalogRecommendations.StateOf("explorer-customization-show-file-ext"));
        Assert.True(CatalogRecommendations.IsMapped("theme-black-accent"));
        Assert.True(CatalogRecommendations.IsMapped("system-no-windows-backup"));
    }

    [Fact]
    public async Task Services_page_shows_its_PowerShell_tweak_cards_and_the_live_list()
    {
        var t = Make();
        var page = t.Page(CataloguePageViewModel.ServicesKey);
        var group = page.Groups.Single();
        Assert.Equal(["advanced-services-all-off", "advanced-services-off", "services-bluetooth-off", "services-printing-off", "services-vpn-off", "services-wifi-off"],
            group.Cards.Select(c => c.Id).Order());
        Assert.Same(t.ServiceList, group.Services);

        // The live list no longer supports AkariOS recommendation selection.
        await t.ServiceList.SelectAsync("AkariOS");
        Assert.Empty(t.Dialogs.Asked);
    }

    [Fact]
    public void Context_menu_page_shows_the_PowerShell_context_menu_tweaks()
    {
        var t = Make();
        var page = t.Page("Catalogue:Customize/Context menu");
        var old = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("explorer-trim-context-menu", old);
        Assert.Contains("explorer-classic-context-menu", old);
        Assert.Contains("context-add-take-ownership", old);
        Assert.Contains("context-remove-print", old);
    }

    [Fact]
    public void Category_pages_show_the_PowerShell_tweak_cards_not_a_catalog_replacement()
    {
        var t = Make();
        var page = t.Page("Catalogue:Customize/Taskbar");
        var old = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("taskbar-show-all-tray-icons", old);
        Assert.Contains("taskbar-unpin-all", old);
        Assert.Contains("taskbar-never-small-icons", old);
        Assert.Contains("taskbar-hide-search", old);

        page = t.Page("Catalogue:Optimize/Power");
        old = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("power-processor-max", old);
        Assert.Contains("power-throttling-off", old);
        Assert.Contains("power-ultimate-plan", old);
    }

    [Fact]
    public void Theme_page_shows_the_PowerShell_theme_tweak_cards_in_their_groups()
    {
        var t = Make();
        var page = t.Page("Catalogue:Customize/Theme");
        Assert.Equal(["Colours", "Lock and sign-in screens"], page.Groups.Select(g => g.Title));
        Assert.Equal(["theme-dark-mode", "theme-black-accent", "theme-no-transparency", "theme-akarios-wallpaper", "theme-black-wallpaper", "theme-no-desktop-spotlight", "theme-no-desktop-icon-changes"],
            page.Groups[0].Cards.Select(c => c.Id));
        Assert.Equal(["theme-no-lock-screen", "theme-black-lock-screen", "theme-no-lock-screen-widgets", "theme-no-sign-in-image", "theme-no-signin-blur", "theme-black-account-pictures"],
            page.Groups[1].Cards.Select(c => c.Id));
    }

    [Fact]
    public void Explorer_and_System_pages_show_the_PowerShell_tweak_cards()
    {
        var t = Make();
        var page = t.Page("Catalogue:Customize/Explorer");
        Assert.Equal("Explorer", page.Title);

        var ids = page.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("explorer-show-extensions", ids);
        Assert.Contains("explorer-no-new-tab", ids);
        Assert.Contains("explorer-folder-options", ids);
        Assert.Contains("explorer-drive-letters", ids);
        Assert.Contains("explorer-windows10-ribbon", ids);

        var system = t.Page("Catalogue:Customize/System");
        var sysIds = system.Groups.SelectMany(g => g.Cards).Select(c => c.Id).ToList();
        Assert.Contains("system-no-autoplay", sysIds);
        Assert.Contains("system-snap", sysIds);
    }
}
