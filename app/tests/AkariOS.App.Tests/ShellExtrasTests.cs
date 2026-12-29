using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;

namespace AkariOS.App.Tests;

/// <summary>
/// The PowerShell app's shell parts brought over last: Optimize's overview (Show-AkariOptimize), the titles as
/// breadcrumbs (Set-AkariHeader, Open-AkariCrumb), a suggestion's card flashed (Open-AkariSuggestion), the match marked in
/// the results (Set-AkariCardHighlight), the first run's search tip (Show-AkariSearchTip).
/// </summary>
public sealed class ShellExtrasTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    [Fact]
    public void Optimize_opens_the_Rust_style_Optimize_section_page()
    {
        Assert.Equal(new NavRoute(NavPage.Catalogue, "Catalogue:Optimize", "Optimize", ""), NavTable.Route("Optimize"));
    }

    [Fact]
    public void A_Section_page_titles_itself_with_its_Section_and_has_no_crumb()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var p = t.Page("Catalogue:Optimize");
        Assert.Equal("Optimize", p.Title);
        Assert.Empty(p.Crumbs);
        Assert.True(p.HasNoCrumbs);

        var results = t.Page("", "plain");
        Assert.Empty(results.Crumbs);
        Assert.True(results.HasNoCrumbs);
    }

    private static Tweak Fixture(string id, string section, string category, string file) =>
        Core.Tests.FixtureTweaks.Create(id, name: id, section: section, category: category, description: "A fixture.",
            registry: [Core.Tests.FixtureTweaks.ValueRow(@"HKCU:\Software\AkariFix", id, "DWord", 1, null)],
            source: $"src/Tweaks/{section}/{category}/{file}");

    [Fact]
    public void Every_Category_page_has_its_Section_and_Category_as_crumbs_and_shows_only_its_own_Tweaks()
    {
        // ADR 0015 (the PowerShell app's pages): Optimize › Section › Category, the second crumb opening the Section;
        // Hardware's Input stays on its own page
        var t = _h.Make(AppHarness.Fixtures()
            .AddTweaks(Fixture("fix-keys", "Customize", "Input", "Keys.ps1"))
            .AddTweaks(Fixture("fix-polling", "Hardware", "Input", "Polling.ps1"))
            .AddTweaks(Fixture("fix-split", "Advanced", "Tuning", "Split.ps1"))
            .AddTweaks(Fixture("fix-services", "Advanced", "Services", "Services.ps1")));

        var input = t.Page("Catalogue:Customize/Input");
        Assert.Equal(["Customize", "Input"], input.Crumbs);
        Assert.Equal(["fix-keys"], input.Groups.SelectMany(g => g.Cards).Select(c => c.Id));

        var tuning = t.Page("Catalogue:Advanced/Tuning");
        Assert.Equal([Core.Tweaks.Catalogue.HeaderOf("Advanced"), "Tuning"], tuning.Crumbs);
        tuning.OpenCrumb(0);
        Assert.Equal(["Catalogue:Advanced"], t.Navigated);

        var advanced = t.Page("Catalogue:Advanced");
        Assert.False(advanced.IsDrill);
        Assert.NotEmpty(advanced.CategoryChips);
        Assert.Empty(advanced.Crumbs);
    }

    [Fact]
    public void Customize_lists_its_Categories_and_each_Category_has_its_own_page()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var header = Core.Tweaks.Catalogue.HeaderOf("Customize");

        // the Section opens its first Category on the Rust UI page, with the Section and Category chips
        var s = t.Page("Catalogue:Customize");
        Assert.False(s.IsDrill);
        Assert.Equal(("Customize", "Look"), (s.HeroSection, s.HeroAccent));
        Assert.Equal(["Optimize", "Customize", "Hardware", "Advanced", "Tools"], s.SectionChips.Select(c => c.Label));
        Assert.Equal("Customize", s.SectionChips.Single(c => c.IsActive).Label);
        var chip = Assert.Single(s.CategoryChips);
        Assert.Equal(("Look", "Catalogue:Customize/Look", true), (chip.Label, chip.Key, chip.IsActive));
        Assert.Equal(["fix-dark"], s.Groups.SelectMany(g => g.Cards).Select(x => x.Id));
        Assert.Equal("1 tweak", s.CountText);
        Assert.False(s.IsEmpty);
        s.OpenCategory(chip.Key);
        Assert.Equal(["Catalogue:Customize/Look"], t.Navigated);
        t.Navigated.Clear();

        // a Category's page: only its cards, Optimize › Customize › Look
        var c = t.Page("Catalogue:Customize/Look");
        Assert.False(c.IsDrill);
        Assert.Equal(["fix-dark"], c.Groups.SelectMany(g => g.Cards).Select(x => x.Id));
        Assert.Equal("Look", c.Title);
        Assert.Equal("Look", c.HeroAccent);
        Assert.Equal([header, "Look"], c.Crumbs);
        Assert.Equal([header], c.CrumbLinks.Select(x => x.Text));
        c.OpenCrumb(1);
        Assert.Empty(t.Navigated);
        c.OpenCrumb(0);
        Assert.Equal(["Catalogue:Customize"], t.Navigated);

        // a suggestion lands on the Category's page with its card to flash
        var p = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav());
        p.OnNavigatedTo(new CatalogueQuery("Catalogue:Customize/Look", "", "fix-dark"));
        Assert.Equal("fix-dark", p.Flash);
    }

    [Fact]
    public void Customize_lists_its_Categories_in_CategoryInfo_order()
    {
        var t = _h.Make();
        var s = t.Page("Catalogue:Customize");
        Assert.Equal(["Optimize", "Customize", "Hardware", "Advanced", "Tools"], s.SectionChips.Select(c => c.Label));
        Assert.Equal("Customize", s.SectionChips.Single(c => c.IsActive).Label);
        // in CategoryInfo's order: Taskbar first (the PowerShell Categories.psd1 order)
        var expected = CategoryInfo.All.Where(x => x.Section == "Customize").Select(x => x.Category)
            .Distinct()
            .Where(n => s.CategoryChips.Any(c => c.Label == Core.Tweaks.Catalogue.CategoryLabel(n)))
            .OrderBy(n => CategoryInfo.Order("Customize", n))
            .Select(Core.Tweaks.Catalogue.CategoryLabel).ToList();
        Assert.Equal(expected, s.CategoryChips.Select(c => c.Label));
        Assert.Equal("Taskbar", s.CategoryChips[0].Label);
        Assert.True(s.CategoryChips[0].IsActive);
        Assert.All(s.CategoryChips, c => Assert.NotEmpty(c.Label));
    }

    [Fact]
    public void A_line_from_Tweak_names_takes_the_first_three()
    {
        Assert.Equal("A, B", CategoryInfo.FromNames(["A", "B"]));
        Assert.Equal("A, B, C, …", CategoryInfo.FromNames(["A", "B", "C", "D"]));
    }

    [Fact]
    public void Every_real_Category_of_every_Section_is_a_chip_on_its_Rust_page()
    {
        var t = _h.Make();
        foreach (var section in t.Catalogue.Sections)
        {
            var s = t.Page("Catalogue:" + section.Section);
            Assert.False(s.IsDrill);
            Assert.Equal(section.Section, s.HeroSection);
            var expected = section.Pages
                .OrderBy(p => CategoryInfo.Order(section.Section, p.Category))
                .ThenBy(p => p.Category, StringComparer.OrdinalIgnoreCase)
                .Select(p => Core.Tweaks.Catalogue.CategoryLabel(p.Category)).ToList();
            Assert.Equal(expected, s.CategoryChips.Select(c => c.Label));
            Assert.Single(s.CategoryChips, c => c.IsActive);
            Assert.All(section.Pages, p => Assert.NotNull(CategoryInfo.Of(section.Section, p.Category)));
        }
    }

    [Fact]
    public void Results_mark_the_match_and_every_other_page_shows_names_plain()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var card = t.Card("fix-plain");
        t.Page("", "LAI");
        Assert.Equal([new TextPart("P", false), new TextPart("lai", true), new TextPart("n", false)], card.NameText.Parts);
        // the same card on its Section page: plain
        t.Page("Catalogue:Optimize");
        Assert.Equal([new TextPart("Plain", false)], card.NameText.Parts);
        t.Page("", "lai");
        t.Page("Catalogue:Optimize");
        Assert.Equal("", card.Query);
    }

    [Fact]
    public void Split_cuts_a_name_around_every_match_ignoring_case()
    {
        Assert.Equal([new TextPart("Game ", false), new TextPart("DVR", true), new TextPart(" off, ", false), new TextPart("dvr", true)],
            TextMatch.Split("Game DVR off, dvr", "dvr"));
        Assert.Equal([new TextPart("a.b", false)], TextMatch.Split("a.b", " "));
        Assert.Equal([new TextPart("a", false), new TextPart(".", true), new TextPart("b", false)], TextMatch.Split("a.b", "."));
    }

    [Fact]
    public void A_suggestion_opens_its_Category_with_its_card_to_flash()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var p = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav());
        p.OnNavigatedTo(new CatalogueQuery("Catalogue:Optimize/Test", "", "fix-plain"));
        Assert.Equal("fix-plain", p.Flash);
        Assert.Contains(p.Groups.Single().Cards, c => c.Id == "fix-plain");
        p.OnNavigatedTo(new CatalogueQuery("Catalogue:Optimize"));
        Assert.Equal("", p.Flash);
    }

    private sealed class NoNav : IShellNavigator
    {
        public void Open(string key) { }
    }

    [Fact]
    public async Task Guided_titles_itself_Install_AkariOS_then_the_step_and_the_first_crumb_goes_back_to_the_chooser()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var i = t.Install;
        Assert.Empty(i.Crumbs);
        i.Guide();
        Assert.Equal(["Install AkariOS", "Apps"], i.Crumbs);
        await i.NextAsync();
        Assert.Equal(["Install AkariOS", "Tweaks"], i.Crumbs);
        i.Selection["fix-plain"] = new Core.Tweaks.Pending("fix-plain", "Plain", Core.Tweaks.TweakMode.Apply, null, false, "Default", "Optimized");
        i.OpenCrumb(0);
        Assert.True(i.IsChoosing);
        Assert.Empty(i.Crumbs);
        // the picks are kept
        Assert.Single(i.Selection);
    }

    private sealed class Settings : ISettingsService
    {
        public Dictionary<string, object?> Values { get; } = [];
        public Task<T?> GetAsync<T>(string key, T? defaultValue = default) => Task.FromResult(Values.TryGetValue(key, out var v) ? (T?)v : defaultValue);
        public Task SetAsync<T>(string key, T value) { Values[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key) { Values.Remove(key); return Task.CompletedTask; }
    }

    [Fact]
    public async Task The_search_tip_shows_until_it_was_seen()
    {
        var settings = new Settings();
        var tip = new SearchTip(settings);
        Assert.True(await tip.ShouldShowAsync());
        await tip.SeenAsync();
        Assert.False(await tip.ShouldShowAsync());
        Assert.Equal("Seen", settings.Values[SearchTip.Key]);
        Assert.Equal("380 Tweaks across Optimize, Customize, Hardware, Advanced and Tools. Press Ctrl+F from anywhere.", SearchTip.Text(380));
    }
}
