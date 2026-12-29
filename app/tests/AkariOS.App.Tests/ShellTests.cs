using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;

namespace AkariOS.App.Tests;

/// <summary>The shell's table and the view models.</summary>
public sealed class ShellTests
{
    private sealed class Navigator : IShellNavigator
    {
        public List<string> Opened { get; } = [];
        public void Open(string key) => Opened.Add(key);
    }

    private sealed class Opener : IShellOpen
    {
        public List<string> Folders { get; } = [];
        public void Url(string url) { }
        public void Folder(string path) => Folders.Add(path);
        public void Program(string path) { }
    }

    private sealed class Theme : IThemeService
    {
        public AppTheme CurrentTheme { get; private set; } = AppTheme.System;
        public Task InitializeAsync() => Task.CompletedTask;
        public Task SetThemeAsync(AppTheme theme) { CurrentTheme = theme; return Task.CompletedTask; }
        public void Toggle() { }
        public Task SetSystemThemeAsync() => SetThemeAsync(AppTheme.System);
    }

    [Fact]
    public void Nav_is_the_PowerShell_apps_pane()
    {
        // Clean pane: the five Catalogue Sections open from Optimize's crumbs and chips, not as nav items
        Assert.Equal([""], NavTable.Groups.Select(g => g.Title));
        Assert.Equal(["Home", "Install AkariOS", "Optimize", "Quick toggles",
            "Software", "Graphics cards", "Install USB", "ISO Builder"], NavTable.Menu.Select(e => e.Label));
        var optimize = NavTable.Menu.Single(e => e.Key == NavTable.Optimize);
        Assert.Empty(optimize.Children);
        
        Assert.Equal([NavTable.Settings], NavTable.Footer.Select(e => e.Key));
        Assert.Equal(NavTable.All.Count(), NavTable.All.Select(e => e.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_Category_has_a_place_in_the_pane()
    {
        // Categories.psd1's every Category: its own item, joined to another's page, or under its Section's item
        foreach (var (section, category, _) in CategoryInfo.All)
        {
            var key = Catalogue.Key(section, category);
            var route = NavTable.Route(key);
            Assert.True(route.NavKey is not null, $"{key} has no item in the pane");
            Assert.NotNull(NavTable.Find(route.NavKey!));
        }
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Hardware/Input", NavTable.Optimize, ""), NavTable.Route("Catalogue:Hardware/Input"));
    }

    [Fact]
    public void Every_nav_entry_has_its_page()
    {
        // W8 brought the last one: no placeholder is left
        Assert.Empty(NavTable.All.Where(e => NavTable.Route(e.Key).Page == NavPage.Placeholder).Select(e => e.Key));
        Assert.All(NavTable.All, e => Assert.Null(NavTable.ComingWith(e.Key)));
        Assert.Equal(new NavRoute(NavPage.Iso, "ISO Builder", "ISO Builder", ""), NavTable.Route("ISO Builder"));
    }

    [Fact]
    public void Routes()
    {
        // Optimize selects its item; every Section and Category selects Optimize too; a search selects none
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Optimize", "Optimize", ""), NavTable.Route("Optimize"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Optimize/Gaming", NavTable.Optimize, ""), NavTable.Route("Catalogue:Optimize/Gaming"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Advanced/Services", NavTable.Optimize, ""), NavTable.Route("Catalogue:Advanced/Services"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Tools", NavTable.Optimize, ""), NavTable.Route("Catalogue:Tools"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Customize", NavTable.Optimize, ""), NavTable.Route("Catalogue:Customize"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Hardware", NavTable.Optimize, ""), NavTable.Route("Catalogue:Hardware"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Optimize", NavTable.Optimize, ""), NavTable.Route("Catalogue:Optimize"));
        Assert.Equal(new NavRoute(NavPage.Catalogue, "", null, "dns"), NavTable.Route("Search:dns"));
        Assert.Equal(NavPage.Home, NavTable.Route("Home").Page);
        Assert.Equal(NavPage.Settings, NavTable.Route("Settings").Page);
        Assert.Equal(NavPage.Install, NavTable.Route("Install AkariOS").Page);
        // Software: the tab it was on; Windows apps / External apps open it on that tab; Downloads and Remove apps (the old
        // pages) are Windows apps
        Assert.Equal(new NavRoute(NavPage.Downloads, NavTable.Software, NavTable.Software, ""), NavTable.Route(NavTable.Software));
        Assert.Equal(new NavRoute(NavPage.Downloads, NavTable.WindowsApps, NavTable.Software, "Windows"), NavTable.Route(NavTable.WindowsApps));
        Assert.Equal(new NavRoute(NavPage.Downloads, NavTable.ExternalApps, NavTable.Software, "External"), NavTable.Route(NavTable.ExternalApps));
        Assert.Equal(new NavRoute(NavPage.Downloads, NavTable.WindowsApps, NavTable.Software, "Windows"), NavTable.Route("Remove apps"));
        Assert.Equal(new NavRoute(NavPage.Downloads, NavTable.WindowsApps, NavTable.Software, "Windows"), NavTable.Route("Downloads"));
        // 'Unattend Generator' (the PowerShell app's old name) opens Install USB
        Assert.Equal(new NavRoute(NavPage.Unattend, "Install USB", "Install USB", ""), NavTable.Route("Unattend Generator"));
    }

    [Fact]
    public void Placeholder_says_which_batch()
    {
        var p = new PlaceholderViewModel();
        p.OnNavigatedTo(new Placeholder("ISO Builder", "W8"));
        Assert.Equal("ISO Builder", p.Title);
        Assert.Contains("batch W8", p.Text);
    }
}
