using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Apps;
using AkariOS.Core.Data;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;


namespace AkariOS.App.ViewModels;

public enum CardState { None, Waiting, Installing, Installed, Failed }

/// <summary>
/// A Downloads card (store cards, picked from mockups): the icon, the full name, the app's type, its description, and
/// at the bottom its source and its action by State (Set-AkariAppCardState): Install, Waiting / Installing with a bar,
/// Installed (Uninstall from its "…" menu when winget installed it), Failed (the reason; Try again).
/// </summary>
public sealed partial class AppCardViewModel(Tweak tweak, AppIcon icon, DownloadsViewModel owner) : ObservableObject
{
    public Tweak Tweak { get; } = tweak;
    public AppIcon Icon { get; } = icon;
    public string Name => Tweak.Name;
    public string Category => AppLists.DownloadCategory(Tweak);

    /// <summary>The finer type under the name (AppType: Game launchers, Utilities…), else the Downloads category.</summary>
    public string Type => string.IsNullOrEmpty(Tweak.AppType) ? Category : Tweak.AppType;

    public string Description => Tweak.Description ?? "";
    public string Source => AppLists.Source(Tweak);
    public string Tip => $"{Tweak.Description}\n{AppLists.Source(Tweak)}".Trim();
    public bool IsCaution => AppLists.InstallMark(Tweak) is not null;
    public string CautionTip => AppLists.InstallMark(Tweak)?.Tip ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstall), nameof(CanSelect), nameof(IsBusy), nameof(IsInstalling), nameof(IsInstalled), nameof(IsFailed), nameof(BusyText), nameof(CanUninstall), nameof(StateText))]
    public partial CardState State { get; set; }

    [ObservableProperty]
    public partial string Why { get; set; } = "";

    public bool CanInstall => State == CardState.None;

    /// <summary>Picked (a click on the card or its box): one that can install for Install (n), an installed one winget can
    /// remove for Uninstall (n). One that starts installing drops out.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public bool CanSelect => State is CardState.None or CardState.Failed || CanUninstall;

    /// <summary>The table's and compact rows' state column.</summary>
    public string StateText => State switch
    {
        CardState.Waiting => "Waiting",
        CardState.Installing => "Installing",
        CardState.Installed => "Installed",
        CardState.Failed => "Failed",
        _ => "Not installed",
    };

    /// <summary>The Software page's section (its AppType).</summary>
    public string Section => SoftwareLists.Section(Tweak);

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !CanSelect) { IsSelected = false; return; }
        owner.SelectionChanged();
    }

    partial void OnStateChanged(CardState value)
    {
        if (!CanSelect && IsSelected) IsSelected = false;
    }
    public bool IsBusy => State is CardState.Waiting or CardState.Installing;

    /// <summary>Installing moves its bar; Waiting holds it empty.</summary>
    public bool IsInstalling => State == CardState.Installing;
    public bool IsInstalled => State == CardState.Installed;
    public bool IsFailed => State == CardState.Failed;
    public string BusyText => State == CardState.Waiting ? "Waiting…" : "Installing…";

    /// <summary>winutil W4's Uninstall, one app at a time: an installed app winget can remove here.</summary>
    public bool CanUninstall => IsInstalled && Tweak.Winget.Count > 0 && string.IsNullOrEmpty(Tweak.RemoveWith);

    [RelayCommand]
    private void Install() => owner.Add(Tweak.Id);

    [RelayCommand]
    private Task Uninstall() => owner.UninstallAsync(this);
}

/// <summary>A heading of the Software page's External apps: its type, how many apps, open or closed (kept while the page
/// is filtered or sorted again).</summary>
public sealed partial class AppSectionViewModel(string title, IReadOnlyList<AppCardViewModel> items, bool expanded, Action<string, bool> toggled)
    : ObservableObject
{
    public string Title { get; } = title;
    public IReadOnlyList<AppCardViewModel> Items { get; } = items;
    public string CountText => $"{Items.Count}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCollapsed))]
    public partial bool IsExpanded { get; set; } = expanded;

    public bool IsCollapsed => !IsExpanded;

    partial void OnIsExpandedChanged(bool value) => toggled(Title, value);
}

/// <summary>
/// The Software page (ADR 0014, N3: Akari-Tool's, its idea and layout only, rule 9), Downloads before: a search and a
/// shared toolbar over the open tab (n selected, Install / Uninstall or Remove selected, Refresh, the view: cards, table
/// or compact rows, Sort, a Select menu; the view and Sort kept in settings.json), the apps in sections one under the
/// other. Two tabs (after Winhance's Software &amp; Apps; its idea and layout only, rule 9): Windows apps
/// (Windows' own: the Remove lists as cards, Remove (n), and Install for a removed one that can come back; it was the
/// Remove apps page) and External apps (Apps.ps1's Show-AkariDownloads, winutil W4: a SelectorBar of categories, a
/// search box, Update all apps, then a grid of app cards whose Install acts right away: queued, installed one at a time
/// (a Run of that one app, no restore point)). Which apps are on this PC is read once a session, quietly. One per app.
/// </summary>
public sealed partial class DownloadsViewModel : ObservableObject, AkariOS.Framework.Navigation.INavigationAware
{
    public const string WindowsSection = "Windows";
    public const string ExternalSection = "External";
    public const string InstalledSection = "Installed";
    private readonly Engine _engine;
    private readonly IBackground _background;
    private readonly IDialogService _dialogs;
    private readonly ShellState _shell;
    private readonly ActivityLog _activity;
    private readonly AppIcons _icons;
    private readonly Dictionary<string, AppCardViewModel> _cards = [];
    private readonly List<string> _queue = [];
    private string? _installing;
    private BusyWork? _busy;
    // installs done since the queue was last empty: the busy toast's "n of m"
    private int _batch;
    private string _query = "";
    private bool _installedRead;
    private readonly ISettingsService? _settings;
    private readonly HashSet<string> _collapsed = [];
    private bool _loadingView;

    public const string ViewKey = "Software.View";
    public const string SortKey = "Software.Sort";

    public DownloadsViewModel(Engine engine, IBackground background, IDialogService dialogs, ShellState shell, ActivityLog activity, AppIcons icons,
        RemoveAppsViewModel windows, ISettingsService? settings = null)
    {
        (_engine, _background, _dialogs, _shell, _activity, _icons, _settings) = (engine, background, dialogs, shell, activity, icons, settings);
        Windows = windows;
        windows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(RemoveAppsViewModel.CountText) or nameof(RemoveAppsViewModel.Apps)) Toolbar();
        };
        _ = LoadViewAsync();
        // a removed Windows app put back goes through the same queue as the other installs
        windows.RestoreRequested = row =>
        {
            if (row.Restore is not { } t) return;
            row.Restoring = true;
            Add(t.Id);
        };
        var n = AppLists.Install(engine.Loaded.Tweaks, engine.System).Count;
        Lead = $"Apps, game launchers, runtimes and tools, installed from winget where possible. {n} in the catalogue.";
        // a Run of Install AkariOS or Remove apps is done: the installs that waited for it start
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellState.Locked) && !_shell.Locked) Next();
        };
    }

    public string Lead { get; }

    /// <summary>Windows apps: Windows' own apps and features, removed or put back.</summary>
    public RemoveAppsViewModel Windows { get; }

    /// <summary>Windows or External; Remove apps (its old page's key) opens Windows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWindows), nameof(IsExternal), nameof(IsInstalledApps), nameof(IsListTab))]
    public partial string Section { get; set; } = WindowsSection;

    public bool IsWindows => Section == WindowsSection;
    public bool IsExternal => Section == ExternalSection;

    /// <summary>Every program and Store app of this PC (<see cref="InstalledAppsViewModel"/>; native only).</summary>
    public bool IsInstalledApps => Section == InstalledSection;

    /// <summary>Windows or External apps: the shared toolbar shows.</summary>
    public bool IsListTab => !IsInstalledApps;

    partial void OnSectionChanged(string value)
    {
        // the window's page follows the tab (Software's item stays selected)
        if (value == WindowsSection) _shell.Page = NavTable.WindowsApps;
        else if (value == ExternalSection) _shell.Page = NavTable.ExternalApps;
        Toolbar();
        Open();
    }

    public void OnNavigatedTo(object? parameter)
    {
        if (parameter is string s && s is WindowsSection or ExternalSection or InstalledSection) Section = s;
        Open();
    }

    public void OnNavigatedFrom() { }

    [ObservableProperty]
    public partial bool IsReading { get; private set; }

    /// <summary>The cards the search shows, in the sections' order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<AppCardViewModel> Shown { get; private set; } = [];

    /// <summary>External apps' sections (SoftwareLists.Sections): a heading per type, empty ones left out.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<AppSectionViewModel> Sections { get; private set; } = [];

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    public bool IsEmpty => !IsReading && Shown.Count == 0 && _cards.Count > 0;

    /// <summary>Every card by Tweak id.</summary>
    public IReadOnlyDictionary<string, AppCardViewModel> Cards => _cards;

    /// <summary>The page's search, over both tabs.</summary>
    public string Query
    {
        get => _query;
        set
        {
            if (!SetProperty(ref _query, value ?? "")) return;
            Windows.Query = _query;
            Filter();
        }
    }

    // ---- the view and Sort (Akari-Tool's), both tabs, kept in settings.json

    public IReadOnlyList<string> ViewLabels => SoftwareLists.ViewLabels;
    public IReadOnlyList<string> SortLabels => SoftwareLists.SortLabels;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCardView), nameof(IsTableView), nameof(IsCompactView), nameof(ViewIndex))]
    public partial AppView View { get; set; }

    public bool IsCardView => View == AppView.Card;
    public bool IsTableView => View == AppView.Table;
    public bool IsCompactView => View == AppView.Compact;

    /// <summary>The view switch's selected index.</summary>
    public int ViewIndex
    {
        get => (int)View;
        set
        {
            if (value >= 0 && value < SoftwareLists.ViewLabels.Count) View = (AppView)value;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortIndex))]
    public partial AppSort Sort { get; set; }

    /// <summary>The Sort dropdown's selected index.</summary>
    public int SortIndex
    {
        get => (int)Sort;
        set
        {
            if (value >= 0 && value < SoftwareLists.SortLabels.Count) Sort = (AppSort)value;
        }
    }

    partial void OnViewChanged(AppView value)
    {
        if (!_loadingView) _ = _settings?.SetAsync(ViewKey, value.ToString());
    }

    partial void OnSortChanged(AppSort value)
    {
        Windows.Sort = value;
        Filter();
        if (!_loadingView) _ = _settings?.SetAsync(SortKey, value.ToString());
    }

    private async Task LoadViewAsync()
    {
        if (_settings is null) return;
        try
        {
            var view = await _settings.GetAsync(ViewKey, nameof(AppView.Card));
            var sort = await _settings.GetAsync(SortKey, nameof(AppSort.NameAsc));
            _loadingView = true;
            if (Enum.TryParse<AppView>(view, out var v)) View = v;
            if (Enum.TryParse<AppSort>(sort, out var o)) Sort = o;
        }
        catch (Exception e) { _engine.Log.Write($"Warning: the Software page's view could not be read ({e.Message})"); }
        finally { _loadingView = false; }
    }

    /// <summary>The table's Name heading: A to Z, again Z to A.</summary>
    [RelayCommand]
    private void SortByName() => Sort = Sort == AppSort.NameAsc ? AppSort.NameDesc : AppSort.NameAsc;

    /// <summary>The table's State heading: installed first, again not installed first.</summary>
    [RelayCommand]
    private void SortByState() => Sort = Sort == AppSort.InstalledFirst ? AppSort.NotInstalledFirst : AppSort.InstalledFirst;

    /// <summary>The page was opened: Windows apps reads its lists (once); External apps its cards (once), then which apps
    /// are on this PC (once a session).</summary>
    public void Open()
    {
        if (IsWindows) { Windows.Shown(); return; }
        if (IsInstalledApps) return;
        if (_cards.Count > 0 || IsReading) { ReadInstalled(); return; }
        IsReading = true;
        _background.Run(() =>
        {
            IReadOnlyList<string> appx = [];
            IReadOnlyDictionary<string, string> logos = new Dictionary<string, string>();
            if (_engine.Services.Apps is { } apps)
            {
                try
                {
                    var all = apps.All();
                    appx = all.Select(p => p.Name).ToList();
                    logos = AppPackages.Logos(all);
                }
                catch (Exception e) { _engine.Log.Write($"Warning: the Store apps could not be read ({e.Message})"); }
            }
            // the Store apps the debloat removes are Windows apps now: only the other installs here
            var items = AppLists.Downloads(_engine.Loaded.Tweaks, _engine.System, appx).Where(i => i.Tweak.Group is null);
            return items.Select(i => new AppCardViewModel(i.Tweak, _icons.Of(i.Tweak, logos), this)).ToList();
        }, r =>
        {
            foreach (var c in r as List<AppCardViewModel> ?? [])
            {
                if (_queue.Contains(c.Tweak.Id)) c.State = CardState.Waiting;
                _cards[c.Tweak.Id] = c;
            }
            IsReading = false;
            Filter();
            ReadInstalled();
        });
    }

    // Start-AkariInstalledRead: one "winget list" and the other apps' Detects, in the background; the page stays usable
    private void ReadInstalled()
    {
        if (_installedRead || _cards.Count == 0) return;
        _installedRead = true;
        var installs = _cards.Values.Select(c => c.Tweak).Where(t => t.Group is null).ToList();
        _background.Run(() =>
        {
            try { return AppKinds.InstalledApps(installs, _engine.Context); }
            catch (Exception e) { _engine.Log.Write($"Warning: the installed apps could not be read ({e.Message})"); return null; }
        }, r =>
        {
            if (r is not IReadOnlyList<string> ids) return;
            var have = ids.ToHashSet(StringComparer.Ordinal);
            // Refresh: an app gone since shows as not installed again
            foreach (var c in _cards.Values.Where(c => c.State is CardState.None or CardState.Installed))
                c.State = have.Contains(c.Tweak.Id) ? CardState.Installed : CardState.None;
            Filter();
        });
    }

    /// <summary>The toolbar's Refresh: what is on this PC read again (Windows apps: its lists).</summary>
    [RelayCommand]
    private void Refresh()
    {
        if (IsWindows) { Windows.Reread(); return; }
        if (IsReading) return;
        _installedRead = false;
        ReadInstalled();
    }

    // ---- several at once: the cards picked, "Install (n)"

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearSelectionCommand))]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectionText))]
    public partial int SelectedCount { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallSelectedCommand))]
    [NotifyPropertyChangedFor(nameof(InstallSelectedText), nameof(HasInstallPicks))]
    public partial int InstallCount { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UninstallSelectedCommand))]
    [NotifyPropertyChangedFor(nameof(UninstallSelectedText), nameof(HasUninstallPicks))]
    public partial int UninstallCount { get; private set; }

    public bool HasSelection => SelectedCount > 0;
    public bool HasInstallPicks => InstallCount > 0;
    public bool HasUninstallPicks => UninstallCount > 0;
    public string SelectionText => $"{SelectedCount} selected";
    public string InstallSelectedText => InstallCount > 0 ? $"Install ({InstallCount})" : "Install";
    public string UninstallSelectedText => UninstallCount > 0 ? $"Uninstall ({UninstallCount})" : "Uninstall";

    /// <summary>The toolbar's count: External apps' picks, or Windows apps' ticks.</summary>
    [ObservableProperty]
    public partial string ToolbarCount { get; private set; } = "0 selected";

    private void Toolbar() => ToolbarCount = IsWindows ? Windows.CountText : SelectionText;

    /// <summary>A card was picked or dropped.</summary>
    public void SelectionChanged()
    {
        var picked = _cards.Values.Where(c => c.IsSelected).ToList();
        SelectedCount = picked.Count;
        UninstallCount = picked.Count(c => c.IsInstalled);
        InstallCount = picked.Count - UninstallCount;
        Toolbar();
    }

    /// <summary>The picked cards that aren't installed into the install queue, in the order shown.</summary>
    [RelayCommand(CanExecute = nameof(HasInstallPicks))]
    private void InstallSelected()
    {
        foreach (var c in Shown.Concat(_cards.Values).Distinct().Where(c => c.IsSelected && !c.IsInstalled).ToList())
        {
            c.IsSelected = false;
            Add(c.Tweak.Id);
        }
    }

    /// <summary>The picked installed cards uninstalled: asked once, then one after another.</summary>
    [RelayCommand(CanExecute = nameof(HasUninstallPicks))]
    private Task UninstallSelected() =>
        UninstallManyAsync([.. Shown.Concat(_cards.Values).Distinct().Where(c => c.IsSelected && c.IsInstalled)]);

    /// <summary>The Select menu: every shown app that can be picked (All), the installed ones, the others, or none;
    /// Windows apps: its shown installed rows, or none.</summary>
    [RelayCommand]
    private void Select(string which)
    {
        if (IsWindows)
        {
            Windows.Apps.SelectShown(r => which is "All" or "Installed");
            Toolbar();
            return;
        }
        var shown = Shown.ToHashSet();
        foreach (var c in _cards.Values)
            c.IsSelected = shown.Contains(c) && c.CanSelect && which switch
            {
                "All" => true,
                "Installed" => c.IsInstalled,
                "NotInstalled" => !c.IsInstalled,
                _ => false,
            };
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ClearSelection()
    {
        foreach (var c in _cards.Values.Where(c => c.IsSelected).ToList()) c.IsSelected = false;
    }

    // the search and Sort over every section; a heading keeps whether it was open
    private void Filter()
    {
        var q = _query.Trim();
        var sections = SoftwareLists.Sections(_cards.Values, c => c.Tweak, c => c.IsInstalled, q, Sort);
        Sections = [.. sections.Select(x => new AppSectionViewModel(x.Title, x.Items, !_collapsed.Contains(x.Title), Toggled))];
        Shown = [.. sections.SelectMany(x => x.Items)];
        EmptyText = q.Length > 0 ? $"No apps match \"{q}\"" : "No apps here";
    }

    private void Toggled(string title, bool open)
    {
        if (open) _collapsed.Remove(title);
        else _collapsed.Add(title);
    }

    // ---- installs: one at a time

    /// <summary>Add-AkariInstall: queued; the next one starts when nothing else is changing the PC.</summary>
    public void Add(string id)
    {
        if (_queue.Contains(id)) return;
        _queue.Add(id);
        if (_cards.TryGetValue(id, out var c)) { c.State = CardState.Waiting; c.Why = ""; }
        Next();
        // one more behind the running install: the busy toast counts it
        if (_installing is not null && _busy is { } b && _batch + _queue.Count > 1) _shell.Report(b, _batch, _batch + _queue.Count);
    }

    /// <summary>An install is waiting or running.</summary>
    public bool Busy => _installing is not null || _queue.Count > 0;

    /// <summary>Installs waiting in the queue (not the one running).</summary>
    public int Waiting => _queue.Count - (_installing is null ? 0 : 1);

    // Start-AkariInstallNext
    private void Next()
    {
        if (_installing is not null || _queue.Count == 0 || _shell.Locked) return;
        var id = _queue[0];
        if (_engine.Find(id) is not { } t) { _queue.RemoveAt(0); Next(); return; }
        _installing = id;
        if (_cards.TryGetValue(id, out var c)) c.State = CardState.Installing;
        var label = $"Installing {t.Name}";
        _busy = _shell.Begin(label);
        // more than one queued: "Installing PuTTY (2 of 3)"
        var total = _batch + _queue.Count;
        if (total > 1) _shell.Report(_busy, _batch, total);
        _engine.Log.Write(label);
        _background.Run(() =>
        {
            try { return _engine.Runner.Run([new PlanItem(id, TweakMode.Apply)], _engine.Find).FirstOrDefault(); }
            catch (Exception e) { _engine.Log.WriteFile($"Error: install {id}: {e}"); return null; }
        }, r => Installed(t, r as Outcome));
    }

    // Complete-AkariInstall: the card says how, the next one starts
    private void Installed(Tweak t, Outcome? o)
    {
        _installing = null;
        _queue.Remove(t.Id);
        _shell.End(_busy);
        _batch = _queue.Count == 0 ? 0 : _batch + 1;
        var card = _cards.GetValueOrDefault(t.Id);
        if (o is { Kind: OutcomeKind.Applied or OutcomeKind.Already })
        {
            if (card is not null) card.State = CardState.Installed;
            // a Windows app put back: its list is read again
            if (IsRestore(t)) Windows.Reread();
            _activity.Add($"Installed {t.Name}", "Downloads", 1, "download");
            _shell.Toast($"{t.Name} is installed", o.Reboot ? "Restart Windows to finish." : "");
        }
        else
        {
            var why = o is { Message.Length: > 0 } ? o.Message : "The install did not run. The details are in akari.log.";
            if (card is not null) (card.Why, card.State) = (why, CardState.Failed);
            foreach (var row in Windows.Apps.Rows.Values.Where(r => r.Restore?.Id == t.Id)) row.Restoring = false;
            _shell.Toast($"{t.Name} was not installed", why, InfoBarSeverity.Error);
        }
        Next();
    }

    private static bool IsRestore(Tweak t) => t.Group == "store" || !string.IsNullOrEmpty(t.RemoveWith);

    // ---- winutil W4: Uninstall (an installed card's menu) and Update all apps

    /// <summary>Start-AkariUninstall for one app (its card's menu).</summary>
    public Task UninstallAsync(AppCardViewModel card) => card.CanUninstall ? UninstallManyAsync([card]) : Task.CompletedTask;

    /// <summary>Start-AkariUninstall: asked once with Get-AkariUninstallText, then each app winget can remove here
    /// uninstalled in the background, one after another.</summary>
    public async Task UninstallManyAsync(IReadOnlyList<AppCardViewModel> cards)
    {
        if (cards.Count == 0 || _shell.IsBusy) return;
        var (text, count) = Selection.UninstallText(cards.Select(c => c.Tweak));
        if (count == 0) { await _dialogs.ShowInfoAsync("Uninstall", text); return; }
        if (!await _dialogs.ConfirmAsync("Uninstall", text, "Uninstall")) return;
        foreach (var c in cards) c.IsSelected = false;
        var go = cards.Where(c => c.CanUninstall).ToList();
        var busy = _shell.Begin(go.Count == 1 ? $"Uninstalling {go[0].Name}" : $"Uninstalling {go.Count} apps");
        var done = new TaskCompletionSource<object?>();
        _background.Run(() => go.Select(card =>
        {
            try { return AppKinds.Uninstall(card.Tweak, _engine.Context); }
            catch (Exception e) { return new Outcome(card.Tweak.Id, TweakMode.Revert, OutcomeKind.Failed, false, e.Message); }
        }).ToList(), r => done.SetResult(r));
        var outcomes = await done.Task as List<Outcome> ?? [];
        _shell.End(busy);
        var failed = new List<(AppCardViewModel Card, Outcome? O)>();
        var gone = 0;
        var reboot = false;
        for (var i = 0; i < go.Count; i++)
        {
            var (card, o) = (go[i], i < outcomes.Count ? outcomes[i] : null);
            if (o is { Kind: OutcomeKind.Reverted or OutcomeKind.Already })
            {
                card.State = CardState.None;
                gone++;
                reboot |= o.Reboot;
                if (o.Kind == OutcomeKind.Reverted) _activity.Add($"Uninstalled {card.Name}", "Downloads", 1, "trash-2");
            }
            else failed.Add((card, o));
        }
        var restart = reboot ? "Restart Windows to finish." : "";
        if (go.Count == 1)
        {
            if (gone == 1) _shell.Toast($"{go[0].Name} is uninstalled", restart);
            else _shell.Toast($"{go[0].Name} was not uninstalled", failed[0].O?.Message is { Length: > 0 } m ? m : "The details are in akari.log.", InfoBarSeverity.Error);
        }
        else if (failed.Count == 0) _shell.Toast($"{gone} apps uninstalled", restart);
        else _shell.Toast($"{gone} of {go.Count} apps uninstalled",
            $"Not uninstalled: {string.Join(", ", failed.Select(f => f.Card.Name))}. The details are in akari.log.", InfoBarSeverity.Warning);
        Filter();
        Next();
    }

    /// <summary>Start-AkariUpdateApps: the Tools Tweak tools-update-apps (one "winget upgrade --all"), asked first.</summary>
    [RelayCommand]
    public async Task UpdateAllAsync()
    {
        if (_engine.Find("tools-update-apps") is not { } t || _shell.IsBusy || Busy) return;
        if (!string.IsNullOrEmpty(t.Confirm) && !await _dialogs.ConfirmAsync(t.Name, t.Confirm, "Update all")) return;
        var busy = _shell.Begin("Updating all apps");
        var done = new TaskCompletionSource<object?>();
        _background.Run(() =>
        {
            try { return _engine.Runner.Run([new PlanItem(t.Id, TweakMode.Apply)], _engine.Find).FirstOrDefault(); }
            catch (Exception e) { return new Outcome(t.Id, TweakMode.Apply, OutcomeKind.Failed, false, e.Message); }
        }, r => done.SetResult(r));
        var o = await done.Task as Outcome;
        _shell.End(busy);
        if (o is { Kind: OutcomeKind.Failed } || o is null)
            _shell.Toast("Apps not updated", o?.Message is { Length: > 0 } m ? m : "The details are in akari.log.", InfoBarSeverity.Error);
        else _shell.Toast("Apps updated", o.Message.Length > 0 ? o.Message : "Every app winget knows is up to date.");
        _installedRead = false;
        ReadInstalled();
    }
}
