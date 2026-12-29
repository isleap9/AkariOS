using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;


namespace AkariOS.App.ViewModels;

/// <summary>
/// Optimize, the Catalogue (src/UI/CataloguePage.ps1; the WPF app's CatalogueView), one per app: the cards (kept per
/// Tweak), their States read in the background one by one, and every change. A change acts right away: confirmed when
/// needed, then queued and run one at a time, the session's restore point first; a Safe Mode Tweak outside Safe Mode
/// waits in the Safe Mode bar instead; Explorer and PC restarts collect in the restart bar.
/// </summary>
public sealed partial class CatalogueViewModel : ObservableObject
{
    private readonly Engine _engine;
    private readonly IBackground _background;
    private readonly IDialogService _dialogs;
    private readonly ShellState _shell;
    private readonly RestoreRule _restore;
    private readonly ActivityLog _activity;
    private readonly Dictionary<string, TweakCardViewModel> _cards = [];
    private readonly Queue<Job> _queue = new();
    private readonly HashSet<string> _explorer = [];
    private readonly HashSet<string> _reboot = [];
    private IReadOnlyList<Tweak>? _tweaks;
    private IReadOnlyList<CatalogueSection>? _sections;

    private readonly ITweakDetailsDialog? _details;

    public CatalogueViewModel(Engine engine, IBackground background, IDialogService dialogs, ShellState shell, RestoreRule restore, ActivityLog activity,
        ITweakDetailsDialog? details = null)
    {
        _details = details;
        _activity = activity;
        _engine = engine;
        _background = background;
        _dialogs = dialogs;
        _shell = shell;
        _restore = restore;
        // a Run of Install AkariOS or Remove apps is done: the changes that waited for it run now
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellState.Locked) && !_shell.Locked) _ = Guard(NextAsync());
        };
    }

    /// <summary>The Tweaks it lists (this PC's).</summary>
    public IReadOnlyList<Tweak> Tweaks => _tweaks ??= Catalogue.Tweaks(_engine.Loaded.Tweaks, _engine.System);

    /// <summary>The engine, for the catalog page's build-aware counts.</summary>
    public Engine Engine => _engine;

    /// <summary>The Sections with their Category pages.</summary>
    public IReadOnlyList<CatalogueSection> Sections => _sections ??= Catalogue.Pages(Tweaks);

    /// <summary>Safe Mode changes waiting for "Restart and apply" (one Run in phases).</summary>
    public Dictionary<string, SafeChange> SafePending { get; } = [];

    /// <summary>A Tweak was applied or reverted here (Home's "changes applied" is read again).</summary>
    public event Action? Applied;

    /// <summary>A Run elsewhere (Install AkariOS) changed Tweaks: Home reads its count again.</summary>
    public void NotifyApplied() => Applied?.Invoke();

    /// <summary>The active power plan changed (Optimize > Power refreshes its plan tiles and cards).</summary>
    public event Action? PowerPlanChanged;

    private PowerPlanService? _powerPlans;
    private bool _powerPlansTried;
    public PowerPlanService? PowerPlans
    {
        get
        {
            if (!_powerPlansTried)
            {
                _powerPlansTried = true;
                if (_engine.Services.PowerCfg is { } cfg) _powerPlans = new PowerPlanService(cfg);
            }
            return _powerPlans;
        }
    }

    /// <summary>Switches to a Windows plan or the AkariOS Power Plan; AkariOS creates its plan as an untouched copy of Ultimate Performance.</summary>
    public async Task UsePowerPlanAsync(PowerPlanPreset preset)
    {
        if (Running || _shell.Locked)
        {
            _shell.Toast("Power plan", "Wait for the current change to finish.", InfoBarSeverity.Informational);
            return;
        }
        if (PowerPlans is not { } plans)
        {
            _shell.Toast("Power plan", "powercfg is not available.", InfoBarSeverity.Error);
            return;
        }
        IReadOnlyList<PowerPlanInfo> installed;
        try { installed = plans.Installed(); }
        catch (Exception e) { _shell.Toast("Power plan", e.Message, InfoBarSeverity.Error); return; }
        var active = plans.ActiveGuid();
        var activeName = installed.FirstOrDefault(p => string.Equals(p.Guid, active, StringComparison.OrdinalIgnoreCase))?.Name ?? "";
        if (preset.Kind == PowerPlanPresetKind.AkariOS && string.Equals(activeName, PowerPlanPreset.AkariName, StringComparison.OrdinalIgnoreCase))
        {
            _shell.Toast(PowerPlanPreset.AkariName, "AkariOS Power Plan is already active.", InfoBarSeverity.Informational);
            return;
        }
        if (preset.Kind != PowerPlanPresetKind.AkariOS && preset.Guid is { } guid &&
            string.Equals(active, guid, StringComparison.OrdinalIgnoreCase))
        {
            _shell.Toast(preset.Name, $"{preset.Name} is already active.", InfoBarSeverity.Informational);
            return;
        }
        if (preset.Kind == PowerPlanPresetKind.Installed && string.Equals(active, preset.Guid, StringComparison.OrdinalIgnoreCase))
        {
            _shell.Toast(preset.Name, $"{preset.Name} is already active.", InfoBarSeverity.Informational);
            return;
        }
        var (title, message, button) = preset.Kind switch
        {
            PowerPlanPresetKind.AkariOS => ("Use AkariOS Power Plan?",
                "AkariOS creates a new power plan called AkariOS Power Plan as an untouched copy of Windows Ultimate Performance and makes it active. Your other power plans are left alone.",
                "Create plan"),
            PowerPlanPresetKind.Windows => ($"Use {preset.Name}?",
                $"The active power plan changes to {preset.Name}. Windows imports it first if it is not installed; its settings are left as Windows made them.",
                "Switch"),
            _ => ($"Use {preset.Name}?",
                $"The active power plan changes to {preset.Name}. Its settings are left as they are.",
                "Switch"),
        };
        if (!await _dialogs.ConfirmAsync(title, message, button, "Cancel")) return;
        Enqueue($"Power plan: {preset.Name}", restore: false, () => { },
            () =>
            {
                try
                {
                    var chosen = preset.Kind switch
                    {
                        PowerPlanPresetKind.AkariOS => CreateAkari(plans),
                        PowerPlanPresetKind.Windows => plans.EnsureWindowsPlan(preset.Guid!, preset.Name),
                        _ => Activate(plans, preset.Guid!),
                    };
                    var name = plans.Installed().FirstOrDefault(p => string.Equals(p.Guid, chosen, StringComparison.OrdinalIgnoreCase))?.Name ?? preset.Name;
                    return new PowerPlanRun(true, $"Active power plan: {name}");
                }
                catch (Exception e)
                {
                    return new PowerPlanRun(false, e.Message);
                }
            },
            r =>
            {
                if (r is PowerPlanRun { Ok: false } failed)
                {
                    _shell.Toast("Power plan", failed.Message, InfoBarSeverity.Error);
                    return;
                }
                var message = r is PowerPlanRun { Message.Length: > 0 } ok ? ok.Message : "Power plan changed.";
                _engine.Log.Write(message);
                _shell.Toast(preset.Name, message, InfoBarSeverity.Success);
                _activity.Add($"Switched power plan to \"{preset.Name}\"", "Optimize", 1, "Power");
                PowerPlanChanged?.Invoke();
                Applied?.Invoke();
            });
    }

    private string CreateAkari(PowerPlanService plans)
    {
        var tweak = _engine.Find("power-ultimate-plan") ?? throw new InvalidOperationException("power-ultimate-plan is not in the catalog.");
        var outcome = _engine.Runner.Run(tweak, TweakMode.Apply);
        if (outcome.Kind is OutcomeKind.Failed or OutcomeKind.Skipped)
            throw new InvalidOperationException(string.IsNullOrEmpty(outcome.Message) ? "Could not create AkariOS Power Plan." : outcome.Message);
        return plans.AkariPlanGuid() ?? plans.ActiveGuid() ?? "";
    }

    private static string Activate(PowerPlanService plans, string guid)
    {
        if (!plans.Installed().Any(p => string.Equals(p.Guid, guid, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("That power plan is no longer installed.");
        plans.Activate(guid);
        return guid;
    }

    private sealed record PowerPlanRun(bool Ok, string Message);

    /// <summary>A change runs now (one at a time, Explorer's and the PC's restart included).</summary>
    public bool Running { get; private set; }

    /// <summary>Changes waiting in the queue (not the one running).</summary>
    public int Queued => _queue.Count;

    private BusyWork? _busy;

    [ObservableProperty]
    public partial bool SafeBarOpen { get; private set; }

    [ObservableProperty]
    public partial string SafeBarText { get; private set; } = "";

    [ObservableProperty]
    public partial bool RestartBarOpen { get; private set; }

    [ObservableProperty]
    public partial string RestartBarText { get; private set; } = "";

    [ObservableProperty]
    public partial bool CanRestartExplorer { get; private set; }

    [ObservableProperty]
    public partial bool CanRestartPc { get; private set; }

    /// <summary>A card, made the first time.</summary>
    private readonly List<TweakCardViewModel> _highlighted = [];

    /// <summary>The search's query marked in these cards' names; every other card shown plain (a card is shared by
    /// every page that shows it).</summary>
    public void Highlight(IEnumerable<TweakCardViewModel> cards, string query)
    {
        foreach (var c in _highlighted) c.Query = "";
        _highlighted.Clear();
        if (query.Trim().Length == 0) return;
        foreach (var c in cards)
        {
            c.Query = query.Trim();
            _highlighted.Add(c);
        }
    }

    public TweakCardViewModel Card(Tweak t) =>
        _cards.TryGetValue(t.Id, out var c) ? c : _cards[t.Id] = new TweakCardViewModel(t, _engine.States.DefaultFor(t),
            (card, mode, value) => _background.Post(() => _ = Guard(ChangeAsync(card.Tweak, mode, value))));

    /// <summary>The search box's suggestions (Get-AkariSuggestions): the six best matches (TweakSearch).</summary>
    public IReadOnlyList<TweakMatch> Suggest(string query) => TweakSearch.Find(Tweaks, query, 6);

    private void Show(TweakCardViewModel c) => c.Update(SafePending.GetValueOrDefault(c.Tweak.Id));

    // ---- States, read in the background

    /// <summary>The Toggles' and Choices' States, read off the UI thread one after another (a card says "Reading…"
    /// until its own arrives); cards busy with a change are left alone.</summary>
    public void ReadStates(IEnumerable<Tweak> tweaks)
    {
        var queue = new Queue<(TweakCardViewModel Card, int Changes)>();
        foreach (var t in tweaks.Where(t => t.Kind != TweakKind.Action))
        {
            var c = Card(t);
            if (c.Busy != CatalogueBusy.None) continue;
            // read before: what it shows stays (and its control stays on) until the new State is there
            if (!c.Known) c.Busy = CatalogueBusy.Reading;
            if (!c.Known || c.Error.Length > 0)
            {
                c.Error = "";
                Show(c);
            }
            queue.Enqueue((c, c.Changes));
        }
        ReadNext(queue);
    }

    private void ReadNext(Queue<(TweakCardViewModel Card, int Changes)> queue)
    {
        if (!queue.TryDequeue(out var next)) return;
        var c = next.Card;
        _background.Run(() => Read(c.Tweak), r =>
        {
            var read = r as StateRead ?? new StateRead(TweakState.Unknown, null);
            if (c.Busy is CatalogueBusy.Reading or CatalogueBusy.None && c.Changes == next.Changes)
            {
                var same = c.Known && c.Busy == CatalogueBusy.None && c.State == read.State && Equals(c.Current, read.Current);
                (c.State, c.Current, c.Busy, c.Known) = (read.State, read.Current, CatalogueBusy.None, true);
                if (!same) Show(c);
            }
            ReadNext(queue);
        });
    }

    private sealed record StateRead(TweakState State, object? Current);

    // a State that can't be read is Unknown
    private StateRead Read(Tweak t)
    {
        var state = TweakState.Unknown;
        try { state = _engine.States.Of(t); } catch (Exception) { }
        object? current = null;
        if (t.Kind == TweakKind.Choice) try { current = _engine.States.ChoiceValue(t); } catch (Exception) { }
        return new StateRead(state, current);
    }

    // ---- changes: right away, one at a time

    /// <summary>A card's control was used (Invoke-AkariCatalogueChange): asks first when the change needs it, then
    /// queues it; a Safe Mode Tweak outside Safe Mode waits in the Safe Mode bar instead.</summary>
    public async Task ChangeAsync(Tweak t, TweakMode mode, object? value = null)
    {
        var c = Card(t);
        if (c.Busy != CatalogueBusy.None || c.NotNative is not null) { Show(c); return; }
        // while a Run of Install AkariOS or Remove apps applies, the change waits in the queue (Waiting…) and runs
        // after it (the plan's W6 decision)
        if (mode == TweakMode.Apply)
        {
            var target = t.Kind == TweakKind.Choice ? value ?? t.Recommended : Selection.Optimized;
            if (Selection.ConfirmText(t, target, c.WindowsDefault) is { } q && !await _dialogs.ConfirmAsync(t.Name, q, "Continue")) { Show(c); return; }
        }
        c.Error = "";
        if (t.SafeMode && !_engine.InSafeMode())
        {
            // the prototype's question: Restart and apply now, Later (it waits in the Safe Mode bar), or Cancel
            var now = false;
            if (mode == TweakMode.Apply && !SafePending.ContainsKey(t.Id))
            {
                var r = await _dialogs.ShowAsync($"{t.Name}?", $"{t.Description}\n\nThis change applies in Safe Mode: AkariOS restarts into it, applies it and restarts back.",
                    "Restart and apply", "Later", "Cancel");
                if (r == ContentDialogResult.None) { Show(c); return; }
                now = r == ContentDialogResult.Primary;
            }
            Catalogue.SetSafePending(SafePending, t, c.State, mode, value, c.Current);
            Show(c);
            UpdateBars();
            if (now) StartSafeRun();
            else if (SafePending.ContainsKey(t.Id) && mode == TweakMode.Apply)
                _shell.Toast("Waiting for Safe Mode", $"\"{t.Name}\" applies the next time AkariOS restarts into Safe Mode.", InfoBarSeverity.Informational);
            return;
        }
        Queue(c, mode, value);
    }

    // a change asked for (and asked about): waiting, then run in the one queue
    private void Queue(TweakCardViewModel c, TweakMode mode, object? value)
    {
        var t = c.Tweak;
        c.Busy = CatalogueBusy.Waiting;
        c.Changes++;
        Show(c);
        var verb = t.Kind == TweakKind.Action ? t.Button.ToLowerInvariant() : mode == TweakMode.Apply ? "apply" : "revert";
        Enqueue($"{t.Name}: {verb}", !(t.Kind == TweakKind.Action && t.Button is "Check" or "Open"),
            () => { c.Busy = CatalogueBusy.Running; Show(c); },
            () =>
            {
                Outcome? o = null;
                try { o = _engine.Runner.Run(t, mode, value); }
                catch (Exception e) { _engine.Log.WriteFile($"Error: {t.Id}: {e}"); }
                return new ChangeDone(o, Read(t));
            },
            r => Changed(c, r));
    }

    /// <summary>
    /// A section's Apply recommended (Akari-Tool's look, ADR 0014): every card in it off AkariOS's value that can go with
    /// the others (<see cref="TweakCardViewModel.CanApplyRecommended"/>) set to it, after one question naming them;
    /// each goes through the one queue as its own change. Returns how many were queued.
    /// </summary>
    public async Task<int> ApplyRecommendedAsync(string section, IReadOnlyList<TweakCardViewModel> cards)
    {
        var targets = cards.Where(c => c.CanApplyRecommended).ToList();
        if (targets.Count == 0) return 0;
        var names = string.Join("\n", targets.Take(12).Select(c => $"- {c.Name}"))
            + (targets.Count > 12 ? $"\n- and {targets.Count - 12} more" : "");
        var caution = targets.Any(c => c.Tweak.Risk == Risk.Caution) ? "\n\nSome of these are marked Caution: read them first." : "";
        var title = section.Length > 0 ? section : "This page";
        if (!await _dialogs.ConfirmAsync($"Apply recommended: {title}",
                $"{targets.Count} setting{(targets.Count == 1 ? "" : "s")} change to AkariOS's recommended value:\n\n{names}{caution}",
                $"Apply {targets.Count}", "Cancel")) return 0;
        foreach (var c in targets)
        {
            c.Error = "";
            Queue(c, c.ApplyRecommendedMode, null);
        }
        return targets.Count;
    }

    /// <summary>
    /// A Power plan preset's tile (<see cref="PowerPresetsViewModel"/>): one question saying how many settings change,
    /// then each through the one queue as its own change. Returns how many were queued.
    /// </summary>
    public async Task<int> ApplyPresetAsync(AkariOS.App.Shell.PowerPreset preset, IReadOnlyList<(TweakCardViewModel Card, AkariOS.App.Shell.PowerChange Change)> changes)
    {
        if (changes.Count == 0)
        {
            _shell.Toast($"{preset.Name} preset", "Every power plan setting already has its value.", InfoBarSeverity.Informational);
            return 0;
        }
        var n = changes.Count;
        if (!await _dialogs.ConfirmAsync($"Use the {preset.Name} preset?",
                $"{n} power plan setting{(n == 1 ? "" : "s")} change to the {preset.Name} preset's values. Each applies to the current power plan, plugged in and on battery.",
                $"Apply {n}", "Cancel")) return 0;
        foreach (var (c, x) in changes)
        {
            c.Error = "";
            Queue(c, x.Mode, x.Value);
        }
        return n;
    }

    // ---- "What it changes" and Undo for one Tweak (native only)

    /// <summary>A card's details button: its values read off the UI thread, then the dialog; its Undo puts the PC's own
    /// values back.</summary>
    public void ShowDetails(TweakCardViewModel c)
    {
        if (_details is null) return;
        _background.Run(() => TweakDetails.Read(c.Tweak, _engine.Context, c.WindowsDefault, _engine.Originals), r =>
        {
            if (r is TweakDetails d) _ = Guard(ShowAsync(c, d));
        });
    }

    private async Task ShowAsync(TweakCardViewModel c, TweakDetails d)
    {
        if (await _details!.ShowAsync(d)) Undo(c);
    }

    /// <summary>The values from before AkariOS first changed the Tweak, queued as any change.</summary>
    public void Undo(TweakCardViewModel c)
    {
        var t = c.Tweak;
        if (_engine.Originals is not { } originals || c.Busy != CatalogueBusy.None) return;
        c.Error = "";
        c.Busy = CatalogueBusy.Waiting;
        c.Changes++;
        Show(c);
        Enqueue($"{t.Name}: undo", restore: true,
            () => { c.Busy = CatalogueBusy.Running; Show(c); },
            () =>
            {
                Outcome o;
                try
                {
                    originals.Undo(t.Id);
                    // the user's own value now: the drift check leaves it
                    _engine.Expected?.Remove(t.Id);
                    _engine.Log.Write($"Reverted: {t.Name} (as it was before AkariOS)");
                    o = new Outcome(t.Id, TweakMode.Revert, OutcomeKind.Reverted, t.Reboot);
                }
                catch (Exception e)
                {
                    _engine.Log.Write($"Failed: {t.Name}: {e.Message}");
                    o = new Outcome(t.Id, TweakMode.Revert, OutcomeKind.Failed, false, e.Message);
                }
                return new ChangeDone(o, Read(t));
            },
            r => Changed(c, r));
    }

    private sealed record ChangeDone(Outcome? Outcome, StateRead Read);

    /// <summary>A queued change: its busy label, whether it gets the session's restore point first, what to show when
    /// it starts, the work (off the UI thread) and what to show with its result.</summary>
    private sealed record Job(string Label, bool Restore, Action Begin, Func<object?> Work, Action<object?> Done);

    /// <summary>Queues a change (a Tweak's, a service's, a task's): run one at a time, after the ones before it.</summary>
    public void Enqueue(string label, bool restore, Action begin, Func<object?> work, Action<object?> done)
    {
        _queue.Enqueue(new Job(label, restore, begin, work, done));
        _ = Guard(NextAsync());
    }

    // the next change; the session's first one gets an AkariOS restore point first (not a Check / Open button), and
    // goes on without one when Windows refuses
    private async Task NextAsync()
    {
        if (Running || _shell.Locked || !_queue.TryDequeue(out var job)) return;
        Running = true;
        job.Begin();
        var restore = job.Restore && _restore.Choose("Optimize");
        if (restore) _restore.Done = true;
        _busy = _shell.Begin(job.Label);
        _engine.Log.Write(job.Label);
        _background.Run(() =>
        {
            if (restore && _engine.RestorePoints?.Create("AkariOS") is { Ok: false })
                _engine.Log.Write("Warning: going on without a restore point");
            return job.Work();
        }, r =>
        {
            Running = false;
            _shell.End(_busy);
            job.Done(r);
            UpdateBars();
            _ = Guard(NextAsync());
        });
    }

    // a Tweak's change is done: the card shows its State read back, a failure, the restarts it needs
    private void Changed(TweakCardViewModel c, object? r)
    {
        var t = c.Tweak;
        c.Busy = CatalogueBusy.None;
        if (r is ChangeDone d)
        {
            (c.State, c.Current) = (d.Read.State, d.Read.Current);
            if (d.Outcome is null) c.Error = "it stopped before its change (see the log)";
            else if (d.Outcome.Kind == OutcomeKind.Failed) c.Error = d.Outcome.Message;
            else if (d.Outcome.Kind is OutcomeKind.Applied or OutcomeKind.Reverted)
            {
                _activity.Add($"{(d.Outcome.Kind == OutcomeKind.Applied ? "Applied" : "Reverted")} \"{t.Name}\"", "Optimize", 1, t.Category);
                Applied?.Invoke();
                if (t.Explorer) _explorer.Add(t.Id);
                if (t.Reboot) _reboot.Add(t.Id);
            }
        }
        else c.Error = "it stopped before its change (see the log)";
        Show(c);
    }

    // a change's own failure is in its card; anything else in akari.log
    private async Task Guard(Task task)
    {
        try { await task; }
        catch (Exception e)
        {
            _engine.Log.WriteFile($"Error: UI: {e}");
            Running = false;
            _shell.End(_busy);
        }
    }

    // ---- the bars

    private void UpdateBars()
    {
        SafeBarText = Catalogue.SafeBarText(SafePending.Count);
        SafeBarOpen = SafePending.Count > 0;
        var lines = Catalogue.RestartBarText(_explorer.Count, _reboot.Count);
        RestartBarText = string.Join(" ", lines);
        RestartBarOpen = lines.Count > 0;
        CanRestartExplorer = _explorer.Count > 0;
        CanRestartPc = _reboot.Count > 0;
    }

    /// <summary>"Restart and apply": the waiting changes in one Run (after the session's restore point): their
    /// Prepares now, then a Run in phases restarts into Safe Mode for them and back (Engine.SafeMode).</summary>
    [RelayCommand]
    public async Task SafeRunAsync()
    {
        if (Running || SafePending.Count == 0) return;
        var n = SafePending.Count;
        if (!await _dialogs.ConfirmAsync("Safe Mode",
                $"AkariOS restarts into Safe Mode now to apply {n} change{(n != 1 ? "s" : "")}, then back to normal. Save your work first.",
                "Restart now", "Cancel")) return;
        StartSafeRun();
    }

    private void StartSafeRun()
    {
        var n = SafePending.Count;
        var plan = SafePending.Select(kv => new PlanItem(kv.Key, kv.Value.Mode, kv.Value.Value)).ToList();
        Enqueue($"Applying {n} change{(n != 1 ? "s" : "")} in Safe Mode", restore: true, () => { },
            () => _engine.Runner.Run(plan, _engine.Find, new PostedProgress(_background, p => { if (_busy is { } b) _shell.Report(b, p); })),
            r =>
            {
                SafePending.Clear();
                // a Prepare that failed (a download) left its change out of Safe Mode: its card says why
                foreach (var o in r as IReadOnlyList<Outcome> ?? [])
                    if (o.Kind == OutcomeKind.Failed && _engine.Find(o.Id) is { } t) Card(t).Error = o.Message;
                foreach (var t in plan.Select(i => _engine.Find(i.Id)).OfType<Tweak>()) Show(Card(t));
            });
    }

    [RelayCommand]
    public void RestartExplorer()
    {
        // a Run or the ISO Builder working: Explorer restarts with it later (the bar stays)
        if (Running || _shell.Locked) return;
        Running = true;
        _busy = _shell.Begin("Restarting Explorer");
        _background.Run(() => { _engine.Explorer.Restart(); return null; }, _ =>
        {
            Running = false;
            _shell.End(_busy);
            _explorer.Clear();
            UpdateBars();
            _ = Guard(NextAsync());
        });
    }

    [RelayCommand]
    public async Task RestartPcAsync()
    {
        if (Running || _engine.Shutdown is not { } shutdown) return;
        if (_shell.Locked)
        {
            await _dialogs.ShowInfoAsync("Restart", $"{_shell.Work.LastOrDefault()?.Label ?? "A Run"} is still running. Restart when it is done.");
            return;
        }
        if (!await _dialogs.ConfirmAsync("Restart", "Restart the PC now? Save your work first.", "Restart now", "Cancel")) return;
        Running = true;
        _busy = _shell.Begin("Restarting the PC");
        _background.Run(() => { shutdown.Restart(); return null; }, _ => { Running = false; _shell.End(_busy); });
    }

    // ---- closing

    /// <summary>Whether closing the window has to ask (<see cref="CanCloseAsync"/>) first.</summary>
    public bool MustAsk => Running || SafePending.Count > 0;

    /// <summary>The window is closing: a change still running asks first; Safe Mode changes waiting ask to be applied
    /// (one Run in phases: the PC restarts) or discarded. False keeps the window open.</summary>
    public async Task<bool> CanCloseAsync()
    {
        if (Running && !await _dialogs.ConfirmAsync("AkariOS", "A change is still running. Close AkariOS anyway? It may be left half done.", "Close anyway", "Wait"))
            return false;
        if (Running || SafePending.Count == 0) return true;
        var n = SafePending.Count;
        var r = await _dialogs.ShowAsync("AkariOS",
            $"{n} change{(n != 1 ? "s are" : " is")} waiting for Safe Mode. Restart and apply {(n != 1 ? "them" : "it")} now, or discard {(n != 1 ? "them" : "it")}?",
            "Restart and apply", "Discard");
        if (r != ContentDialogResult.Primary) return true;
        await SafeRunAsync();
        return false;
    }
}
