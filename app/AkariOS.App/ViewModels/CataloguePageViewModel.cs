using AkariOS.Core.Settings;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.ViewModels;
using AkariOS.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>What a Catalogue page shows: a Section (<c>Catalogue:Optimize</c>: its Categories), a Category's own page
/// (<c>Catalogue:Optimize/Gaming</c>: its cards), or, with a query, the search's results.
/// Flash: a search suggestion's Tweak id, its card scrolled to and flashed (Open-AkariSuggestion).</summary>
public sealed record CatalogueQuery(string Key, string Query = "", string Flash = "");

/// <summary>A Category's row on a drill-down Section's page (Windows 11 Settings' look): its name, glyph, a line
/// saying what is inside, how many Tweaks; it opens the Category's own page.</summary>
public sealed record CategoryLink(string Key, string Name, string Glyph, int Count, string Description = "")
{
    public string DisplayName => Core.Tweaks.Catalogue.CategoryLabel(Name);
    public string CountText => $"{Count} tweak{(Count == 1 ? "" : "s")}";
}

/// <summary>A group of Category rows (Desktop, Behaviour; "" = a Section's only group, no heading).</summary>
public sealed record CategoryGroup(string Title, IReadOnlyList<CategoryLink> Links)
{
    public bool HasTitle => Title.Length > 0;
}

/// <summary>A Section or Category chip on the Optimize page: its label, where it goes, and whether it is the one shown.</summary>
public sealed record OptimizeChip(string Label, string Key, bool IsActive);

/// <summary>
/// A section of a Catalogue page: its heading and cards (a Category's page: its sections from
/// <see cref="SettingGroups"/>, "" = no heading; search results: "Section › Category"); the Services and Scheduled
/// tasks pages list what is on the PC under their Tweaks.
/// </summary>
public sealed class CatalogueGroup
{
    public CatalogueGroup(string key, string title, IReadOnlyList<TweakCardViewModel> cards,
        ServicesListViewModel? services = null, TasksListViewModel? tasks = null, StartupListViewModel? startup = null, GamesListViewModel? games = null,
        PickListViewModel? pick = null, DiskSpaceViewModel? disk = null)
        => (Key, Title, Cards, Services, Tasks, Startup, Games, Pick, Disk) = (key, title, cards, services, tasks, startup, games, pick, disk);

    public string Key { get; }
    public string Title { get; }
    public IReadOnlyList<TweakCardViewModel> Cards { get; }
    public ServicesListViewModel? Services { get; }
    public TasksListViewModel? Tasks { get; }
    public StartupListViewModel? Startup { get; }
    public GamesListViewModel? Games { get; }
    public PickListViewModel? Pick { get; }
    public DiskSpaceViewModel? Disk { get; }

    public bool HasTitle => Title.Length > 0;
    public bool HasPick => Pick is not null;
    public bool HasDisk => Disk is not null;
    public bool HasGames => Games is not null;
    public bool HasServices => Services is not null;
    public bool HasTasks => Tasks is not null;
    public bool HasStartup => Startup is not null;
    public bool HasCards => Cards.Count > 0;
}

/// <summary>
/// A Catalogue page, a drill-down (Windows 11 Settings' pattern, where the PowerShell app's Show-AkariCataloguePage
/// is one long page whose SelectorBar scrolls): a Section's page lists its Categories as rows in groups
/// (<see cref="CategoryInfo"/>), each Category has its own page with its cards (Optimize › Section › Category); the
/// search's results (Show-AkariSearchResults) list every match by Category. The cards and every change are the one
/// <see cref="CatalogueViewModel"/>'s.
/// </summary>
public sealed partial class CataloguePageViewModel(CatalogueViewModel catalogue, ServicesListViewModel services, TasksListViewModel tasks, IShellNavigator navigator,
    StartupListViewModel? startup = null, GamesListViewModel? games = null, DriversListViewModel? drivers = null, DevicesListViewModel? devices = null, DiskSpaceViewModel? disk = null)
    : ViewModelBase, INavigationAware
{
    public static readonly string ServicesKey = Core.Tweaks.Catalogue.Key("Advanced", "Services");
    public static readonly string TasksKey = Core.Tweaks.Catalogue.Key("Advanced", "Scheduled tasks");
    public static readonly string StartupKey = Core.Tweaks.Catalogue.Key("Tools", "Startup");
    public static readonly string DriversKey = Core.Tweaks.Catalogue.Key("Tools", "Drivers");
    public static readonly string DevicesKey = Core.Tweaks.Catalogue.Key("Tools", "Cleanup");
    public static readonly string GamesKey = Core.Tweaks.Catalogue.Key("Optimize", "Gaming");
    public static readonly string PowerPlanKey = Core.Tweaks.Catalogue.Prefix + PowerPlanPresets.Page;
    public static readonly string UpdatesKey = Core.Tweaks.Catalogue.Key("Optimize", "Update");

    public CatalogueViewModel Catalogue => catalogue;

    /// <summary>The sections' data: src/UI/SettingGroups.psd1 (tests give their own).</summary>
    public IReadOnlyList<SettingSection> SectionData { get; set; } = SettingGroups.All;

    /// <summary>A Section's own page: its Categories (no cards), in their groups' order.</summary>
    public IReadOnlyList<CategoryLink> Categories { get; private set; } = [];

    /// <summary>The same Categories in their groups (CategoryInfo).</summary>
    public IReadOnlyList<CategoryGroup> CategoryGroups { get; private set; } = [];

    public bool IsDrill => Categories.Count > 0;

    private string _sectionKey = "";

    /// <summary>A Category card clicked: its own page.</summary>
    public void OpenCategory(string key) => navigator.Open(key);

    /// <summary>A Section chip clicked: its Rust-style Optimize page.</summary>
    public void OpenSection(string key) => navigator.Open(key);

    /// <summary>The page search box's Enter: the search results page.</summary>
    public void Search(string query)
    {
        var text = query.Trim();
        if (text.Length > 0) navigator.Open(NavTable.SearchPrefix + text);
    }

    /// <summary>The Rust UI Optimize page's hero: Section in white + Category (or search) in crimson.</summary>
    public string HeroSection { get; private set; } = "";
    public string HeroAccent { get; private set; } = "";
    public string HeroLead { get; private set; } = "";
    public string HeroIconKey { get; private set; } = "Optimize";
    public IReadOnlyList<OptimizeChip> SectionChips { get; private set; } = [];
    public IReadOnlyList<OptimizeChip> CategoryChips { get; private set; } = [];
    public bool ShowChips => !IsSearch && SectionChips.Count > 0;

    private readonly List<TweakCardViewModel> _watchedApply = [];

    /// <summary>The page has an AkariOS-tagged setting Apply recommended may set (not an Action, Advanced or
    /// Safe Mode one, nor one the native app can't change).</summary>
    public bool HasApplyRecommended => !IsSearch && Groups.Any(g => g.Cards.Any(c =>
        c.IsAkariOS && !c.IsAction && c.Tweak.Risk != Risk.Advanced && !c.Tweak.SafeMode && c.NotNative is null));

    /// <summary>Apply recommended is on while an AkariOS-tagged setting on this page differs from AkariOS's value.</summary>
    public bool CanApplyRecommended => Groups.Any(g => g.Cards.Any(c => c.CanApplyRecommended));

    /// <summary>One button on the page: sets every AkariOS-tagged setting that differs to its recommended value (not
    /// Advanced or Safe Mode ones, which stay for their own switch).</summary>
    [RelayCommand(CanExecute = nameof(CanApplyRecommended))]
    private Task ApplyRecommended() =>
        catalogue.ApplyRecommendedAsync(Title ?? "", [.. Groups.SelectMany(g => g.Cards).Where(c => c.IsAkariOS)]);

    private void OnApplyCardChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TweakCardViewModel.CanApplyRecommended)) return;
        OnPropertyChanged(nameof(CanApplyRecommended));
        ApplyRecommendedCommand.NotifyCanExecuteChanged();
    }

    private void ClearApplyWatchers()
    {
        foreach (var c in _watchedApply) c.PropertyChanged -= OnApplyCardChanged;
        _watchedApply.Clear();
    }

    public string Subtitle { get; private set; } = "";

    public bool IsSearch { get; private set; }

    public IReadOnlyList<CatalogueGroup> Groups { get; private set; } = [];

    private PowerPresetsViewModel? _presets;

    /// <summary>Optimize &gt; Power's plan tiles, above the setting cards.</summary>
    public PowerPresetsViewModel? Presets
    {
        get => _presets;
        private set
        {
            if (!SetProperty(ref _presets, value)) return;
            OnPropertyChanged(nameof(HasPresets));
        }
    }

    public bool HasPresets => Presets is not null;

    /// <summary>A suggestion's Tweak: its card is scrolled to and flashed ("" = none).</summary>
    public string Flash { get; private set; } = "";

    /// <summary>The title as a breadcrumb (Set-AkariHeader): Optimize › the Section (› the Category on a Category's
    /// page); none on the results.</summary>
    public IReadOnlyList<string> Crumbs { get; private set; } = [];

    public bool HasCrumbs => Crumbs.Count > 0;
    public bool HasNoCrumbs => Crumbs.Count == 0;

    /// <summary>The line above the heading: every crumb but the last (the heading itself), each a link.</summary>
    public IReadOnlyList<CrumbLink> CrumbLinks => [.. Crumbs.Take(Math.Max(0, Crumbs.Count - 1)).Select((c, i) => new CrumbLink(c, () => OpenCrumb(i)))];

    // where each crumb but the last goes
    private IReadOnlyList<string> _crumbKeys = [];

    private void SetCrumbs(IReadOnlyList<string> crumbs, IReadOnlyList<string> keys) => (Crumbs, _crumbKeys) = (crumbs, keys);

    /// <summary>A crumb clicked: a Category's Section (Advanced, Tools: their own items), or Optimize's overview and the
    /// Section for a page the pane has no item for.</summary>
    public void OpenCrumb(int index)
    {
        if (index >= Crumbs.Count - 1 || index >= _crumbKeys.Count) return;
        navigator.Open(_crumbKeys[index]);
    }

    public string CountText { get; private set; } = "";

    public string EmptyText => Groups.Count > 0 || IsDrill ? "" : IsSearch ? "No tweak matches." : "Nothing here yet.";

    public bool IsEmpty => Groups.Count == 0 && !IsDrill;

    /// <summary>The count and Refresh: not on a Section's list of Categories.</summary>
    public bool HasCards => !IsDrill;

    public void OnNavigatedTo(object? parameter)
    {
        if (parameter is not CatalogueQuery q) return;
        Show(q);
    }

    public void OnNavigatedFrom() => ClearApplyWatchers();

    /// <summary>Builds the page and reads its States. The five Sections use the Rust UI Optimize page: a hero,
    /// Section and Category chips, and the chosen Category's cards; a Section key shows its first Category.</summary>
    public void Show(CatalogueQuery q)
    {
        ClearApplyWatchers();
        Presets?.Detach();
        Presets = null;
        var tweaks = catalogue.Tweaks;
        IsSearch = q.Query.Trim().Length > 0;
        Categories = [];
        CategoryGroups = [];
        SectionChips = [];
        CategoryChips = [];
        HeroSection = "";
        HeroAccent = "";
        HeroLead = "";
        HeroIconKey = "Optimize";
        var pageKey = q.Key;
        if (IsSearch)
        {
            // the best match's Category first
            var found = Core.Tweaks.TweakSearch.Find(tweaks, q.Query).Select(m => m.Tweak)
                .Where(t => Core.Tweaks.Catalogue.Key(t) is var k && k != ServicesKey && k != TasksKey).ToList();
            Title = $"Results for “{q.Query.Trim()}”";
            Subtitle = "Every section of Optimize";
            HeroSection = "Search";
            HeroAccent = $"“{q.Query.Trim()}”";
            HeroIconKey = "Search";
            Crumbs = [];
            _crumbKeys = [];
            Groups = found.GroupBy(t => Core.Tweaks.Catalogue.Key(t))
                .Select(g =>
                {
                    var p = Core.Tweaks.Catalogue.Placement(g.First());
                    return new CatalogueGroup(g.Key, $"{Core.Tweaks.Catalogue.HeaderOf(p.Section)} › {Core.Tweaks.Catalogue.CategoryLabel(p.Category)}",
                        g.Select(catalogue.Card).ToList());
                })
                .ToList();
        }
        else
        {
            var split = Core.Tweaks.Catalogue.Split(q.Key);
            var sectionName = split?.Section ?? (q.Key.StartsWith(Core.Tweaks.Catalogue.Prefix, StringComparison.OrdinalIgnoreCase)
                ? q.Key[Core.Tweaks.Catalogue.Prefix.Length..]
                : q.Key);
            var section = catalogue.Sections.FirstOrDefault(s => string.Equals(s.Section, sectionName, StringComparison.OrdinalIgnoreCase));
            var header = Core.Tweaks.Catalogue.HeaderOf(sectionName);
            _sectionKey = Core.Tweaks.Catalogue.Prefix + sectionName;
            Subtitle = "Each change applies right away.";
            var pages = section?.Pages ?? [];
            var ordered = pages
                .OrderBy(p => CategoryInfo.Order(sectionName, p.Category))
                .ThenBy(p => p.Category, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var active = split is null
                ? ordered.FirstOrDefault()
                : ordered.FirstOrDefault(p => string.Equals(p.Key, q.Key, StringComparison.OrdinalIgnoreCase));
            pageKey = active?.Key ?? q.Key;
            Title = split is null ? header : Core.Tweaks.Catalogue.CategoryLabel(split.Value.Category);
            HeroSection = sectionName;
            HeroAccent = active is null ? "" : Core.Tweaks.Catalogue.CategoryLabel(active.Category);
            HeroIconKey = sectionName;
            SectionChips = [.. Core.Tweaks.Catalogue.Sections.Select(s => new OptimizeChip(s, Core.Tweaks.Catalogue.Prefix + s,
                string.Equals(s, sectionName, StringComparison.OrdinalIgnoreCase)))];
            CategoryChips = [.. ordered.Select(p => new OptimizeChip(Core.Tweaks.Catalogue.CategoryLabel(p.Category), p.Key,
                active is not null && string.Equals(p.Key, active.Key, StringComparison.OrdinalIgnoreCase)))];
            if (split is null) SetCrumbs([], []);
            else SetCrumbs([header, Title], [_sectionKey]);
            // the active Category's cards, then a Category joined to it (Hardware's Input on Customize's), under its own Section
            List<Core.Tweaks.CataloguePage> shownPages = active is null ? [] : [active];
            if (active is not null)
                shownPages.AddRange(NavTable.JoinedInto(active.Key)
                    .SelectMany(j => catalogue.Sections.SelectMany(s => s.Pages).Where(p => p.Key == j)));
            Groups = [.. shownPages.SelectMany(p => Sections(p, p.Key == pageKey ? "" : Core.Tweaks.Catalogue.HeaderOf(Core.Tweaks.Catalogue.Split(p.Key)?.Section ?? "")))];
            // Optimize > Power: the plan tiles above the page's tweak cards.
            if (string.Equals(pageKey, PowerPlanKey, StringComparison.OrdinalIgnoreCase) && PowerPlanPresets.All.Count > 0)
                Presets = new PowerPresetsViewModel(catalogue, [.. Groups.SelectMany(g => g.Cards)]);
            if (Groups.Any(g => g.HasServices)) services.Show();
            if (Groups.Any(g => g.HasTasks)) tasks.Show();
            if (Groups.Any(g => g.HasStartup)) startup?.Show();
            if (Groups.Any(g => g.HasGames)) games?.Show();
            foreach (var g in Groups) g.Pick?.Show();
            foreach (var g in Groups) g.Disk?.Show();
        }
        Flash = q.Flash;
        catalogue.Highlight(Groups.SelectMany(g => g.Cards), IsSearch ? q.Query : "");
        foreach (var c in Groups.SelectMany(g => g.Cards)) { c.PropertyChanged += OnApplyCardChanged; _watchedApply.Add(c); }
        var n = Groups.Sum(g => g.Cards.Count);
        CountText = $"{n} tweak{(n == 1 ? "" : "s")}";
        HeroLead = CountText;
        OnPropertyChanged(string.Empty);
        ApplyRecommendedCommand.NotifyCanExecuteChanged();
        Refresh();
    }

    /// <summary>
    /// A Category's sections (<see cref="SettingGroups"/>): each titled one with its cards in its order, then any card
    /// none names (a new Tweak: More; SettingGroupsTests fails on one); none listed = one untitled section, or the
    /// joined Category's under its Section's name. The page's own lists (services, tasks…) go under its last section.
    /// </summary>
    private IEnumerable<CatalogueGroup> Sections(Core.Tweaks.CataloguePage p, string joinedTitle)
    {
        var cards = Core.Tweaks.Catalogue.List(catalogue.Tweaks, p.Key, "")
            .Select(catalogue.Card).ToList();
        var parts = new List<(string Title, List<TweakCardViewModel> Cards)>();
        var listed = SettingGroups.Of(p.Key, SectionData);
        if (listed.Count == 0) parts.Add((joinedTitle, cards));
        else
        {
            var left = cards.ToList();
            foreach (var s in listed)
            {
                var mine = s.Tweaks.Select(id => left.FirstOrDefault(c => c.Id == id)).OfType<TweakCardViewModel>().ToList();
                left.RemoveAll(mine.Contains);
                if (mine.Count > 0) parts.Add((s.Name, mine));
            }
            // More only beside titled sections: none of them on this PC = the page's one untitled section
            if (left.Count > 0) parts.Add((parts.Count > 0 ? CategoryInfo.More : joinedTitle, left));
            if (parts.Count == 0) parts.Add((joinedTitle, []));
        }
        for (var i = 0; i < parts.Count; i++)
        {
            var last = i == parts.Count - 1;
            yield return new CatalogueGroup(p.Key, parts[i].Title, parts[i].Cards,
                last && p.Key == ServicesKey ? services : null, last && p.Key == TasksKey ? tasks : null, last && p.Key == StartupKey ? startup : null,
                last && p.Key == GamesKey ? games : null, last ? (p.Key == DriversKey ? drivers : p.Key == DevicesKey ? devices : null) : null,
                last && p.Key == DevicesKey ? disk : null);
        }
    }

    /// <summary>Reads the page's States again.</summary>
    [RelayCommand]
    public void Refresh()
    {
        catalogue.ReadStates(Groups.SelectMany(g => g.Cards).Select(c => c.Tweak));
    }
}
