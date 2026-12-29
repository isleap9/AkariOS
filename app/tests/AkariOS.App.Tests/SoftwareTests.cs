using System.Text.RegularExpressions;
using AkariOS.App.ViewModels;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;

namespace AkariOS.App.Tests;

/// <summary>The Software page (ADR 0014, N3: Akari-Tool's): sections, the search over them, Sort, the view, the Select
/// menu, Install / Uninstall selected and Refresh, on the repo's Tweaks with winget and the Store packages faked.</summary>
public sealed class SoftwareTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class Settings : ISettingsService
    {
        public Dictionary<string, object?> Values { get; } = [];
        public Task<T?> GetAsync<T>(string key, T? defaultValue = default) => Task.FromResult(Values.TryGetValue(key, out var v) ? (T?)v : defaultValue);
        public Task SetAsync<T>(string key, T value) { Values[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key) { Values.Remove(key); return Task.CompletedTask; }
    }

    // winget lists these installs as on this PC
    private static void Have(AppTest t, params string[] ids)
    {
        var lines = ids.Select(id => $"{id}  {t.Engine.Find(id)!.Winget[0]}  1.0");
        t.Winget.Answer = a => a[0] == "list" ? new(0, ["Name  Id  Version", .. lines]) : null;
    }

    private static DownloadsViewModel External(AppTest t)
    {
        var d = t.Downloads;
        d.Section = DownloadsViewModel.ExternalSection;
        return d;
    }

    [Fact]
    public void Sections_follow_the_types_and_each_is_sorted()
    {
        var t = _h.Make();
        var all = t.Engine.Loaded.Tweaks;
        var putty = all.Single(x => x.Id == "install-putty");
        Assert.Equal(putty.AppType, SoftwareLists.Section(putty));
        Assert.Equal(AppLists.DownloadRestore, SoftwareLists.Section(all.First(x => x.AppType == AppLists.RestoreType)));
        // the search reads the name, the description and the type
        Assert.True(SoftwareLists.Matches(putty, "PUTTY"));
        Assert.True(SoftwareLists.Matches(putty, putty.AppType!));
        Assert.False(SoftwareLists.Matches(putty, "nothing like it"));

        var installs = all.Where(x => x.Category == "Install" && x.AppType == "Browsers").ToList();
        var names = SoftwareLists.Sort(installs, x => x, _ => false, AppSort.NameAsc).Select(x => x.Name).ToList();
        Assert.Equal(names.Order(StringComparer.CurrentCultureIgnoreCase), names);
        Assert.Equal(Enumerable.Reverse(names), SoftwareLists.Sort(installs, x => x, _ => false, AppSort.NameDesc).Select(x => x.Name));
        // installed first / last keep the name order within each
        var last = names[^1];
        Assert.Equal(last, SoftwareLists.Sort(installs, x => x, x => x.Name == last, AppSort.InstalledFirst)[0].Name);
        Assert.Equal(last, SoftwareLists.Sort(installs, x => x, x => x.Name != last, AppSort.NotInstalledFirst)[0].Name);
    }

    [Fact]
    public void Sort_reorders_every_section_and_a_closed_heading_stays_closed()
    {
        var t = _h.Make();
        Have(t, "install-putty");
        var d = External(t);
        var util = d.Sections.Single(s => s.Items.Any(c => c.Tweak.Id == "install-putty"));
        Assert.NotEqual("install-putty", util.Items[0].Tweak.Id);
        util.IsExpanded = false;
        d.SortIndex = (int)AppSort.InstalledFirst;
        Assert.Equal(AppSort.InstalledFirst, d.Sort);
        util = d.Sections.Single(s => s.Title == util.Title);
        Assert.Equal("install-putty", util.Items[0].Tweak.Id);
        Assert.False(util.IsExpanded);
        // the table's headings: Name, again the other way; State, again the other way
        d.SortByNameCommand.Execute(null);
        Assert.Equal(AppSort.NameAsc, d.Sort);
        d.SortByNameCommand.Execute(null);
        Assert.Equal(AppSort.NameDesc, d.Sort);
        d.SortByStateCommand.Execute(null);
        d.SortByStateCommand.Execute(null);
        Assert.Equal(AppSort.NotInstalledFirst, d.Sort);
    }

    [Fact]
    public void The_view_and_Sort_are_kept_in_settings()
    {
        var t = _h.Make();
        var settings = new Settings();
        var d = new DownloadsViewModel(t.Engine, t.Work, t.Dialogs, t.Shell, t.Activity, t.Icons, t.Remove, settings);
        Assert.Equal((AppView.Card, AppSort.NameAsc, true), (d.View, d.Sort, d.IsCardView));
        d.ViewIndex = (int)AppView.Table;
        d.Sort = AppSort.NameDesc;
        Assert.True(d.IsTableView);
        Assert.Equal(("Table", "NameDesc"), (settings.Values[DownloadsViewModel.ViewKey], settings.Values[DownloadsViewModel.SortKey]));
        // the Windows lists take the Sort too
        Assert.Equal(AppSort.NameDesc, t.Remove.Sort);

        var again = new DownloadsViewModel(t.Engine, t.Work, t.Dialogs, t.Shell, t.Activity, t.Icons, t.Remove, settings);
        Assert.Equal((AppView.Table, AppSort.NameDesc), (again.View, again.Sort));
        // a value it doesn't know: the defaults
        settings.Values[DownloadsViewModel.ViewKey] = "Tiles";
        Assert.Equal(AppView.Card, new DownloadsViewModel(t.Engine, t.Work, t.Dialogs, t.Shell, t.Activity, t.Icons, t.Remove, settings).View);
    }

    [Fact]
    public void Select_picks_among_the_shown_apps()
    {
        var t = _h.Make();
        Have(t, "install-putty");
        var d = External(t);
        d.SelectCommand.Execute("Installed");
        Assert.Equal(["install-putty"], d.Cards.Values.Where(c => c.IsSelected).Select(c => c.Tweak.Id));
        Assert.Equal((1, 0, 1, "Uninstall (1)", "Install"), (d.SelectedCount, d.InstallCount, d.UninstallCount, d.UninstallSelectedText, d.InstallSelectedText));
        Assert.Equal("1 selected", d.ToolbarCount);
        // the search narrows what Select reaches
        d.Query = "discord";
        d.SelectCommand.Execute("NotInstalled");
        Assert.Equal(d.Shown.Select(c => c.Tweak.Id).Order(), d.Cards.Values.Where(c => c.IsSelected).Select(c => c.Tweak.Id).Order());
        Assert.Contains("install-discord", d.Shown.Select(c => c.Tweak.Id));
        Assert.DoesNotContain("install-putty", d.Shown.Select(c => c.Tweak.Id));
        d.Query = "";
        d.SelectCommand.Execute("All");
        Assert.Equal(d.Cards.Values.Count(c => c.CanSelect), d.SelectedCount);
        d.SelectCommand.Execute("None");
        Assert.Equal(0, d.SelectedCount);
    }

    [Fact]
    public async Task Uninstall_selected_asks_once_for_them_all()
    {
        var t = _h.Make();
        Have(t, "install-putty", "install-discord");
        var d = External(t);
        var (putty, discord) = (d.Cards["install-putty"], d.Cards["install-discord"]);
        Assert.Equal((CardState.Installed, CardState.Installed), (putty.State, discord.State));
        t.Winget.Answer = null;
        putty.IsSelected = discord.IsSelected = true;
        Assert.True(d.UninstallSelectedCommand.CanExecute(null));
        Assert.False(d.InstallSelectedCommand.CanExecute(null));
        // Cancel: nothing happens
        await d.UninstallSelectedCommand.ExecuteAsync(null);
        Assert.Single(t.Dialogs.Asked);
        Assert.Equal(CardState.Installed, putty.State);
        t.Dialogs.Answers.Enqueue("Uninstall");
        await d.UninstallSelectedCommand.ExecuteAsync(null);
        Assert.Contains("- PuTTY", t.Dialogs.Asked[^1]);
        Assert.Contains("- Discord", t.Dialogs.Asked[^1]);
        Assert.Equal((CardState.None, CardState.None), (putty.State, discord.State));
        Assert.Equal(0, d.SelectedCount);
        Assert.Equal("2 apps uninstalled", t.Toasts[^1]);
    }

    [Fact]
    public void Refresh_reads_what_is_on_this_PC_again()
    {
        var t = _h.Make();
        Have(t, "install-putty");
        var d = External(t);
        Assert.Equal(CardState.Installed, d.Cards["install-putty"].State);
        Have(t, "install-discord");
        d.RefreshCommand.Execute(null);
        Assert.Equal((CardState.None, CardState.Installed), (d.Cards["install-putty"].State, d.Cards["install-discord"].State));

        // Windows apps: its lists are read again
        d.Section = DownloadsViewModel.WindowsSection;
        var before = t.Remove.Apps;
        d.RefreshCommand.Execute(null);
        Assert.NotSame(before, t.Remove.Apps);
    }

    [Fact]
    public void Windows_apps_are_four_sections_sorted_searched_and_picked_from_the_toolbar()
    {
        var t = _h.Make();
        t.Packages.Add(["Microsoft.WindowsCalculator", "Microsoft.WindowsStore"]);
        var d = t.Downloads;
        d.Open();
        var apps = t.Remove.Apps;
        Assert.Equal(AppsStepViewModel.RemoveLists, apps.RemoveTables.Select(x => x.Name));
        var store = apps.RemoveTables[0];
        Assert.True(store.HasShown);
        // Sort: installed first puts the Calculator first
        d.Sort = AppSort.InstalledFirst;
        Assert.True(store.ShownRows[0].Installed);
        // the shared search, kept when the lists are read again
        d.Query = "calculator";
        Assert.Equal(["appx/Microsoft.WindowsCalculator"], store.ShownRows.Select(r => r.Tweak.Id));
        Assert.False(apps.RemoveTables[3].HasShown);
        t.Remove.Reread();
        Assert.Equal(["appx/Microsoft.WindowsCalculator"], t.Remove.Apps.RemoveTables[0].ShownRows.Select(r => r.Tweak.Id));
        Assert.Equal(AppSort.InstalledFirst, t.Remove.Apps.RemoveTables[0].Sort);
        // Select: the shown installed rows, ticked with no question; the count follows
        d.SelectCommand.Execute("Installed");
        Assert.True(t.Remove.Apps.Rows["appx/Microsoft.WindowsCalculator"].IsChecked);
        Assert.Equal(("1 selected", "Remove (1)"), (d.ToolbarCount, t.Remove.RemoveText));
        d.SelectCommand.Execute("None");
        Assert.Equal("0 selected", d.ToolbarCount);
    }

    // N3b: the old catalogue's apps AkariOS lacked, the install files that came from the native app (src/Tweaks/Apps/Install)
    private static readonly string[] NoIcon = ["install-meld", "install-open-shell", "install-sucrose", "install-explorerpatcher", "install-input-leap"];

    [Fact]
    public void The_native_installs_are_data_only_each_in_a_section_with_its_icon()
    {
        var t = _h.Make(new EmbeddedSourceFiles());
        var dir = Path.Combine(Core.Tests.Repo.Src, "Tweaks", "Apps", "Install");
        var ids = Directory.GetFiles(dir, "*.ps1").Select(File.ReadAllText)
            // the header (an Action's "# Action:" line first) says where it came from
            .Where(x => x.Split('\n').Select(l => l.TrimStart('﻿')).TakeWhile(l => l.StartsWith('#')).Any(l => l.StartsWith("# From the native app", StringComparison.Ordinal)))
            .Select(x => Regex.Match(x, @"Id\s*=\s*'([^']+)'").Groups[1].Value).ToList();
        Assert.Equal(63, ids.Count);
        var src = t.Engine.Loaded.Tweaks.Where(x => x.Category == "Install" && !ids.Contains(x.Id)).SelectMany(x => x.Winget)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        foreach (var id in ids)
        {
            var tw = t.Engine.Find(id);
            Assert.True(tw is { Kind: TweakKind.Action, Section: "Apps", Category: "Install", AkariOS: false }, id);
            // a winget id each, none AkariOS already installs, and no code: the engine installs it
            Assert.Single(tw!.Winget);
            Assert.DoesNotContain(tw.Winget[0], src);
            Assert.Empty(tw.Blocks);
            Assert.NotEqual(SoftwareLists.Other, SoftwareLists.Section(tw));
            if (!NoIcon.Contains(id) && t.Icons.Of(tw, null).Image is null) missing.Add(id);
        }
        Assert.Equal("", string.Join(", ", missing));
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }
}
