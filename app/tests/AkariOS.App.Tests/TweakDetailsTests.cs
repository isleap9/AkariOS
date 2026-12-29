using AkariOS.Core.Tweaks;

namespace AkariOS.App.Tests;

/// <summary>A card's "What it changes" and Undo, on fixture Tweaks.</summary>
public sealed class TweakDetailsTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private AppTest Make() => _h.Make(AppHarness.Fixtures());

    private static void Mine(AppTest t) => t.Engine.Registry.SetValue(@"HKCU:\Software\AkariFix", "Plain", 7u, "DWord");

    [Fact]
    public void The_dialog_shows_the_values_and_closing_it_changes_nothing()
    {
        var t = Make();
        Mine(t);
        t.Catalogue.ShowDetails(t.Card("fix-plain"));
        var d = Assert.Single(t.Details.Shown);
        Assert.Equal(("Plain", false), (d.Name, d.CanUndo));
        Assert.Equal(("7", "1", "Not set"), (d.Rows[0].Now, d.Rows[0].Applied, d.Rows[0].Default));
        Assert.Equal((7u, 0), (t.Fix("Plain"), t.Points.Points.Count));
        Assert.Equal((true, false), (t.Card("fix-plain").HasDetails, t.Card("fix-run").HasDetails));
        // a Choice: its Recommended and Windows default
        t.Catalogue.ShowDetails(t.Card("fix-pick"));
        Assert.Equal(("Not set", "1", "2"), (t.Details.Shown[1].Rows[0].Now, t.Details.Shown[1].Rows[0].Applied, t.Details.Shown[1].Rows[0].Default));
    }

    [Fact]
    public void Undo_puts_the_pcs_own_value_back_where_the_switch_gives_windows_default()
    {
        var t = Make();
        Mine(t);
        t.Page("Catalogue:Optimize/Test");
        var c = t.Card("fix-plain");
        c.IsOn = true;
        c.IsOn = false;
        Assert.Null(t.Fix("Plain"));
        c.IsOn = true;
        t.Details.Undo = true;
        t.Catalogue.ShowDetails(c);
        Assert.True(t.Details.Shown.Single().CanUndo);
        Assert.Equal((7u, "Custom value", false), (t.Fix("Plain"), c.StateLine, c.IsOn));
        // not drift any more, the restart bar as for any change, one restore point for the session
        Assert.False(t.Engine.Expected!.All().ContainsKey("fix-plain"));
        Assert.True(t.Catalogue.CanRestartExplorer);
        Assert.Single(t.Points.Points);
        // nothing left to undo
        t.Details.Undo = false;
        t.Catalogue.ShowDetails(c);
        Assert.False(t.Details.Shown[1].CanUndo);
    }

    [Fact]
    public void An_undo_that_fails_says_so_on_the_card()
    {
        var t = Make();
        var c = t.Card("fix-plain");
        t.Catalogue.Undo(c);
        Assert.Equal("Failed: its earlier values aren't saved any more", c.StateLine);
        Assert.Equal(CatalogueBusy.None, c.Busy);
    }
}
