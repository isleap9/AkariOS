using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.App.Tests;

/// <summary>The setting pages in Akari-Tool's look (ADR 0014, N2): sections from src/UI/SettingGroups.psd1, the
/// pills, "n differ from recommended" and Apply recommended.</summary>
public sealed class SettingRowsTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class NoNav : IShellNavigator
    {
        public void Open(string key) { }
    }

    [Fact]
    public void The_data_names_each_Tweak_of_a_listed_Category_once()
    {
        // the embedded Tweaks (src/Tweaks)
        var t = _h.Make(new EmbeddedSourceFiles());
        var all = SettingGroups.Read(new EmbeddedSourceFiles());
        Assert.NotEmpty(all);
        Assert.Equal(SettingGroups.All, all, (a, b) => a.Page == b.Page && a.Name == b.Name && a.Tweaks.SequenceEqual(b.Tweaks));
        foreach (var page in all.GroupBy(s => s.Page, StringComparer.OrdinalIgnoreCase))
        {
            // a real Category with titled sections, no title twice (Catalogue.Placement matches the PowerShell app)
            var key = Catalogue.Prefix + page.Key;
            Assert.True(CategoryInfo.All.Any(c => Catalogue.Key(c.Section, c.Category) == key), $"{page.Key} is not a Category");
            Assert.All(page, s => Assert.NotEqual("", s.Name));
            Assert.Equal(page.Select(s => s.Name).Distinct(), page.Select(s => s.Name));

            // every id once, each a Tweak of this Category; every one-file Tweak of it named (none falls under More)
            var ids = page.SelectMany(s => s.Tweaks).ToList();
            Assert.Equal(ids.Distinct(), ids);
            foreach (var id in ids)
                Assert.True(t.Engine.Loaded.Find(id) is { } tw && Catalogue.Key(tw) == key, $"{id} is not in {page.Key}");
            // the shared src/ Tweaks only: the native catalogue has a few embedded extras with no src/ file
            var mine = t.Engine.Loaded.Tweaks.Where(tw => Catalogue.Key(tw) == key && !tw.Id.Contains('/')
                && File.Exists(Path.Combine(Core.Tests.Repo.Root, tw.Source))).Select(tw => tw.Id);
            Assert.Empty(mine.Except(ids));
        }
    }

    [Fact]
    public void A_real_page_shows_its_sections_in_order()
    {
        var t = _h.Make(new EmbeddedSourceFiles());
        var gaming = t.Page("Catalogue:Optimize/Gaming");
        var expected = SettingGroups.Of("Catalogue:Optimize/Gaming").Select(s => s.Name)
            .Where(n => gaming.Groups.Any(g => g.Title == n)).ToList();
        Assert.Equal(expected, gaming.Groups.Select(g => g.Title));
        Assert.DoesNotContain(gaming.Groups, g => g.Title == CategoryInfo.More);
        Assert.True(gaming.HasApplyRecommended);
    }

    private static readonly IReadOnlyList<SettingSection> FixSections =
    [
        new("Optimize/Test", "First", ["fix-plain", "fix-safe"]),
        new("Optimize/Test", "Second", ["fix-reboots"]),
    ];

    private CataloguePageViewModel Page(AppTest t, string key)
    {
        var p = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav()) { SectionData = FixSections };
        p.OnNavigatedTo(new CatalogueQuery(key));
        return p;
    }

    [Fact]
    public void Sections_follow_the_data_then_More_and_an_unlisted_page_is_one_untitled_section()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var p = Page(t, "Catalogue:Optimize/Test");
        Assert.Equal(["First", "Second", CategoryInfo.More], p.Groups.Select(g => g.Title));
        Assert.Equal(["fix-plain", "fix-safe"], p.Groups[0].Cards.Select(c => c.Id));
        Assert.Equal(["fix-reboots"], p.Groups[1].Cards.Select(c => c.Id));
        Assert.Equal(["fix-asking", "fix-pick"], p.Groups[2].Cards.Select(c => c.Id).Order());

        var other = Page(t, "Catalogue:Optimize/Other");
        var only = Assert.Single(other.Groups);
        Assert.False(only.HasTitle);
    }

    [Fact]
    public void A_pill_says_where_a_setting_stands()
    {
        var t = _h.Make(AppHarness.Fixtures());
        Page(t, "Catalogue:Optimize/Test");
        var c = t.Card("fix-plain");
        Assert.Equal((SettingPill.WindowsDefault, true, false), (c.Pill, c.IsDefaultPill, c.ShowRowLine));
        c.IsOn = true;
        Assert.Equal((SettingPill.Recommended, true), (c.Pill, c.IsRecommendedPill));
        t.Engine.Registry.SetValue(@"HKCU:\Software\AkariFix", "Plain", 5u, "DWord");
        t.Catalogue.ReadStates([c.Tweak]);
        Assert.Equal((SettingPill.Custom, true), (c.Pill, c.IsCustomPill));
        // busy: no pill, the line says it
        t.Work.Hold = true;
        c.IsOn = true;
        Assert.Equal((SettingPill.None, true), (c.Pill, c.ShowRowLine));
        t.Work.Release();
        Assert.Equal(SettingPill.Recommended, c.Pill);
        // an Action has none
        Page(t, "Catalogue:Optimize/Other");
        Assert.Equal(SettingPill.None, t.Card("fix-run").Pill);
    }

    [Fact]
    public void One_page_Apply_recommended_asks_once_and_sets_only_the_AkariOS_tagged_settings()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var p = Page(t, "Catalogue:Optimize/Test");
        Assert.True(p.HasApplyRecommended);
        Assert.True(p.CanApplyRecommended);

        // Cancel: nothing changes
        p.ApplyRecommendedCommand.Execute(null);
        Assert.Single(t.Dialogs.Asked);
        Assert.Contains("- Plain", t.Dialogs.Asked[0]);
        Assert.DoesNotContain("- Reboots", t.Dialogs.Asked[0]); // not AkariOS-tagged
        Assert.DoesNotContain("- Safe", t.Dialogs.Asked[0]);    // Safe Mode, left for its own switch
        Assert.Null(t.Fix("Plain"));

        t.Dialogs.Answers.Enqueue("Apply 1");
        p.ApplyRecommendedCommand.Execute(null);
        Assert.Equal(1u, t.Fix("Plain"));
        Assert.Null(t.Fix("Reboots")); // off recommended but not tagged AkariOS: untouched
        Assert.Null(t.Fix("Safe"));    // Safe Mode: untouched
        Assert.False(p.CanApplyRecommended);
        Assert.False(p.ApplyRecommendedCommand.CanExecute(null));
        Assert.True(p.HasApplyRecommended);
    }

}
