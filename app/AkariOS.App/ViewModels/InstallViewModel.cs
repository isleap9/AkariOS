using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;
using AkariOS.Core.Runs;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A step of the stepper: its number, name, and Done / Current / "" (to come).</summary>
public sealed record StepItem(int Number, string Name, string State)
{
    public bool IsDone => State == "Done";
    public bool IsCurrent => State == "Current";
    public bool HasLine => Number > 1;
    public bool IsToCome => State == "";
    public double TextOpacity => IsToCome ? 0.6 : 1;
    public string NumberText => $"{Number}";
}

/// <summary>One phase of One-click as the chooser explains it.</summary>
public sealed record PhaseItem(int Number, string Name, string Text)
{
    public string NumberText => $"{Number}";
}

/// <summary>Which One-click setup the Install AkariOS page starts.</summary>
public enum OneClickTier { Standard, Lite }

/// <summary>
/// Install AkariOS: two One-click setups, Standard and Lite, and a shared browser row. Starting one uses the
/// recommended picks after a single confirmation; Customize opens those picks as one page of grouped rows instead of
/// the old question-by-question dialogs. Both make the session's restore point in the window, then hand the preset to
/// the install screen (InstallRunViewModel); the window stays open.
/// </summary>
public sealed partial class InstallViewModel : ObservableObject
{
    /// <summary>$AkariOneClickPhases.</summary>
    public static IReadOnlyList<PhaseItem> Phases { get; } =
    [
        new(1, "Prepare", "Allows scripts, makes a restore point, gets the graphics driver cleanup ready"),
        new(2, "Drivers", "Restarts into Safe Mode and removes graphics drivers with Display Driver Uninstaller"),
        new(3, "Safe Mode", "Applies the security changes that only work in Safe Mode, then restarts back"),
        new(4, "Debloat and tweaks", "Removes Store apps and features, applies every AkariOS Tweak, installs your apps"),
        new(5, "Finish", "Rebuilds performance counters, applies the final registry set, restarts one last time"),
    ];

    /// <summary>What One-click Lite does, as the chooser explains it.</summary>
    public static IReadOnlyList<PhaseItem> LitePhases { get; } =
    [
        new(1, "Prepare", "Makes a restore point, installs your browser, 7-Zip and the Visual C++ runtimes"),
        new(2, "Debloat and tweaks", "Removes the lite app list, OneDrive, Xbox and optionally Edge/WebView2; applies the lite script's privacy, interface, system, services, tasks, power and cleanup settings"),
    ];

    /// <summary>Confirm-AkariOneClick with the recommended picks on a desktop (the warning follows the picks:
    /// OneClickPicks.ConfirmText).</summary>
    public static string OneClickWarning => OneClickPicks.ConfirmText(new OneClickChoices());

    /// <summary>Confirm-AkariOneClick's Lite warning with the recommended picks.</summary>
    public static string LiteWarning => OneClickPicks.LiteConfirmText(new LiteChoices());

    private const string ChooserLead = "Choose how much AkariOS does, and which browser it installs. A restore point is made first.";

    private static readonly (string Title, string[] Keys)[] StandardGroups =
    [
        ("Apps", ["KeepEdge", "KeepOneDrive", "StoreApps", "KeepXbox"]),
        ("Security and drivers", ["Security", "Drivers"]),
        ("Windows", ["Update", "Notifications", "Ipv4Only"]),
        ("Look and feel", ["Theme", "Wallpaper", "Taskbar", "Animations"]),
        ("Extras", ["TimerResolution"]),
    ];

    private static readonly (string Title, string[] Keys)[] LiteGroups =
    [
        ("Apps", ["Install7Zip", "RemoveApps", "RemoveXbox", "RemoveOneDrive", "WebView2"]),
        ("Privacy", ["Location", "AppPermissions", "BackgroundApps", "ClipboardHistory", "DefenderSamples", "SharedAccess"]),
        ("Interface", ["DarkTheme", "Transparency", "ShowFiles", "ExplorerThisPc", "ClassicContextMenu", "CleanTaskbar", "MouseKeys"]),
        ("System", ["PowerUltimate", "UsbSuspend", "Hibernate", "Priority", "BitLocker", "MemoryCompression"]),
        ("Cleanup", ["CleanTemp", "ReservedStorage", "DiskCleanup"]),
    ];

    private readonly Engine _engine;
    private readonly IBackground _background;
    private readonly IDialogService _dialogs;
    private readonly ShellState _shell;
    private readonly RestoreRule _restore;
    private readonly CatalogueViewModel _catalogue;
    private readonly OneClickHandoff _oneClick;
    private readonly AppIcons _icons;

    private readonly Dictionary<string, int> _standardPicks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _litePicks = new(StringComparer.Ordinal);
    private string _selectedBrowserId = OneClickPicks.DefaultBrowser;
    private OneClickTier _customTier = OneClickTier.Standard;

    public InstallViewModel(Engine engine, IBackground background, IDialogService dialogs, ShellState shell, RestoreRule restore,
        CatalogueViewModel catalogue, OneClickHandoff oneClick, AppIcons icons)
    {
        (_engine, _background, _dialogs, _shell, _restore, _catalogue, _oneClick, _icons) =
            (engine, background, dialogs, shell, restore, catalogue, oneClick, icons);
        var browsers = new List<OneClickOptionItem>();
        foreach (var (id, name) in OneClickText.Browsers)
        {
            var browserId = id;
            var tweak = _engine.Loaded.Tweaks.FirstOrDefault(t => string.Equals(t.Id, browserId, StringComparison.OrdinalIgnoreCase));
            var item = new OneClickOptionItem("OneClickBrowser", "Browser", browserId, browsers.Count, name,
                browserId == _selectedBrowserId, PickBrowser)
            {
                Icon = tweak is null ? null : _icons.Of(tweak, null),
            };
            browsers.Add(item);
        }
        BrowserOptions = browsers;
    }

    [ObservableProperty]
    public partial string Subheading { get; private set; } = ChooserLead;

    /// <summary>The chooser's phases (statics don't bind).</summary>
    public IReadOnlyList<PhaseItem> PhaseList => Phases;

    /// <summary>Lite's phases (statics don't bind).</summary>
    public IReadOnlyList<PhaseItem> LitePhaseList => LitePhases;

    /// <summary>The shared browser row: Helium, Google Chrome, Brave and Firefox.</summary>
    public IReadOnlyList<OneClickOptionItem> BrowserOptions { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosing))]
    public partial bool IsCustomizing { get; private set; }

    public bool IsChoosing => !IsCustomizing;

    [ObservableProperty]
    public partial string CustomTitle { get; private set; } = "";

    [ObservableProperty]
    public partial string CustomStartText { get; private set; } = "Start One-click";

    [ObservableProperty]
    public partial IReadOnlyList<OneClickSection> CustomSections { get; private set; } = [];

    // ---- Start

    /// <summary>Start Standard One-click (the chooser's first card).</summary>
    [RelayCommand]
    private Task StartStandard() => StartOneClickAsync(OneClickTier.Standard);

    /// <summary>Start Lite One-click (the chooser's second card).</summary>
    [RelayCommand]
    private Task StartLite() => StartOneClickAsync(OneClickTier.Lite);

    /// <summary>Start from the Customize screen, with the picks made there.</summary>
    [RelayCommand]
    private Task StartCustom() => StartOneClickAsync(_customTier);

    /// <summary>Start-AkariOneClick: one confirmation, the session's restore point here in the window (a refusal
    /// asks again), then the picked preset is handed to the install screen (the window stays open).</summary>
    public async Task StartOneClickAsync(OneClickTier tier = OneClickTier.Standard)
    {
        if (_shell.IsBusy || _shell.Locked || _catalogue.Running)
        {
            await _dialogs.ShowInfoAsync("AkariOS One-click", "Wait until the changes running now are done, then start One-click.");
            return;
        }
        var lite = tier == OneClickTier.Lite;
        var name = lite ? OneClickPicks.LitePreset : "AkariOS";
        if (_engine.Presets.Find(name) is not { } preset)
        {
            await _dialogs.ShowErrorAsync("AkariOS One-click", $"The {name} preset is missing from this build.");
            return;
        }
        Preset applied;
        if (lite)
        {
            var picks = LiteChoices();
            if (!await _dialogs.ConfirmAsync("Start One-click Lite?", OneClickText.LiteConfirm(picks), "Start One-click")) return;
            applied = OneClickPicks.ApplyLite(preset, picks);
            foreach (var note in OneClickPicks.LiteNotes(picks)) _engine.Log.WriteFile(note);
        }
        else
        {
            var picks = StandardChoices();
            if (!await _dialogs.ConfirmAsync("Start One-click Standard?", OneClickText.StandardConfirm(picks), "Start One-click")) return;
            applied = OneClickPicks.Apply(preset, picks);
            foreach (var note in OneClickPicks.Notes(picks)) _engine.Log.WriteFile(note);
        }
        if (!_restore.Choose("OneClick")) { Hand(applied); return; }
        var busy = _shell.Begin("Creating a restore point");
        var done = new TaskCompletionSource<object?>();
        _background.Run(() => _engine.RestorePoints!.Create("AkariOS"), r => done.SetResult(r));
        var result = await done.Task;
        _shell.End(busy);
        if (result is RestoreResult { Ok: false } failed
            && !await _dialogs.ConfirmAsync("AkariOS One-click", $"AkariOS could not create a restore point:\n\n{failed.Message}\n\nRun AkariOS One-click without a restore point?", "Run anyway"))
        {
            _engine.Log.Write("One-click cancelled: no restore point.");
            return;
        }
        _restore.Done = true;
        Hand(applied);
    }

    // ---- Customize

    /// <summary>Open the Customize screen for a setup: all its picks as grouped rows, recommended ones selected.</summary>
    [RelayCommand]
    private void CustomizeStandard() => OpenCustomize(OneClickTier.Standard);

    [RelayCommand]
    private void CustomizeLite() => OpenCustomize(OneClickTier.Lite);

    public void OpenCustomize(OneClickTier tier)
    {
        _customTier = tier;
        var lite = tier == OneClickTier.Lite;
        CustomTitle = lite ? "Customize One-click Lite" : "Customize One-click Standard";
        CustomStartText = lite ? "Start Lite" : "Start One-click";
        Subheading = lite
            ? "Pick what One-click Lite does. Recommended options are already selected."
            : "Pick what One-click Standard does. Recommended options are already selected.";
        CustomSections = BuildSections(tier);
        IsCustomizing = true;
    }

    [RelayCommand]
    private void Back() => BackToChooser();

    public void BackToChooser()
    {
        IsCustomizing = false;
        Subheading = ChooserLead;
    }

    [RelayCommand]
    private void ResetCustom() => ResetToRecommended();

    /// <summary>Put this setup's picks and the browser back on their recommended values.</summary>
    public void ResetToRecommended()
    {
        if (_customTier == OneClickTier.Lite) _litePicks.Clear();
        else _standardPicks.Clear();
        ResetBrowser();
        if (IsCustomizing) CustomSections = BuildSections(_customTier);
    }

    private void PickBrowser(OneClickOptionItem picked)
    {
        foreach (var option in BrowserOptions)
            if (!ReferenceEquals(option, picked)) option.Sync(false);
        _selectedBrowserId = picked.Id;
    }

    private void ResetBrowser()
    {
        _selectedBrowserId = OneClickPicks.DefaultBrowser;
        foreach (var option in BrowserOptions) option.Sync(option.Id == _selectedBrowserId);
    }

    // ---- Picks

    private OneClickChoices StandardChoices()
    {
        var chassis = _engine.System.Chassis;
        var questions = Questions(OneClickTier.Standard).Where(q => q.Key != "Browser").ToList();
        var picks = OneClickPicks.ToChoices(questions, _standardPicks, chassis);
        return picks with { Browser = _selectedBrowserId };
    }

    private LiteChoices LiteChoices()
    {
        var laptop = _engine.System.Chassis == Chassis.Laptop;
        var questions = Questions(OneClickTier.Lite).Where(q => q.Key != "Browser").ToList();
        var picks = OneClickPicks.ToLiteChoices(questions, _litePicks, laptop);
        return picks with { Browser = _selectedBrowserId };
    }

    private IReadOnlyList<OneClickQuestion> Questions(OneClickTier tier)
    {
        var browsers = OneClickPicks.Browsers(_engine.Loaded.Tweaks);
        if (tier == OneClickTier.Lite)
            return OneClickPicks.LiteQuestions(browsers, CurrentPriority(), _engine.System.Chassis == Chassis.Laptop);
        var chassis = _engine.System.Chassis;
        var isHome = _engine.System.Edition.StartsWith("Core", StringComparison.OrdinalIgnoreCase);
        return OneClickPicks.Questions(browsers, chassis, isHome);
    }

    private IReadOnlyList<OneClickSection> BuildSections(OneClickTier tier)
    {
        var questions = Questions(tier).Where(q => q.Key != "Browser").ToList();
        var picks = tier == OneClickTier.Lite ? _litePicks : _standardPicks;
        var groups = tier == OneClickTier.Lite ? LiteGroups : StandardGroups;
        var sections = new List<OneClickSection>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (title, keys) in groups)
        {
            var rows = new List<OneClickOptionRow>();
            foreach (var key in keys)
            {
                var q = questions.FirstOrDefault(x => x.Key == key);
                if (q is null) continue;
                used.Add(key);
                rows.Add(Row(tier, q, picks));
            }
            if (rows.Count > 0) sections.Add(new OneClickSection(title, rows));
        }
        var rest = questions.Where(q => !used.Contains(q.Key)).Select(q => Row(tier, q, picks)).ToList();
        if (rest.Count > 0) sections.Add(new OneClickSection("More", rest));
        return sections;
    }

    private static OneClickOptionRow Row(OneClickTier tier, OneClickQuestion q, Dictionary<string, int> picks)
    {
        var selected = picks.TryGetValue(q.Key, out var picked) && picked >= 0 && picked < q.Options.Count ? picked : q.Selected;
        var options = new List<OneClickOptionItem>();
        for (var index = 0; index < q.Options.Count; index++)
        {
            var at = index;
            var item = new OneClickOptionItem($"{tier}-{q.Key}", q.Key, "", at, q.Options[at].Text, at == selected, option =>
            {
                foreach (var sibling in options)
                    if (!ReferenceEquals(sibling, option)) sibling.Sync(false);
                picks[q.Key] = option.Index;
            });
            options.Add(item);
        }
        return new OneClickOptionRow(q.Key, q.Title, q.Text, options);
    }

    private string? CurrentPriority()
    {
        try
        {
            var v = _engine.Registry.GetValue(@"HKLM:\SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation");
            return v is null ? null : "0x" + Convert.ToUInt32(v).ToString("X2");
        }
        catch (Exception) { return null; }
    }

    private void Hand(Preset preset)
    {
        _engine.Log.WriteFile($"One-click started: {preset.Path}");
        _oneClick.Start(preset);
    }
}
