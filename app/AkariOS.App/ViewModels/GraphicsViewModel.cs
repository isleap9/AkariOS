using System.Collections.ObjectModel;
using System.Globalization;
using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Gpus;
using AkariOS.Core.Machine;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.Services;
using AkariOS.Framework.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;


namespace AkariOS.App.ViewModels;

/// <summary>A point of a fan curve on the page: its temperature and the speed there.</summary>
public sealed partial class GpuCurvePoint(int temp) : ObservableObject
{
    public int Temp => temp;
    public string Label => $"At {temp} °C";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpeedText))]
    public partial double Speed { get; set; } = GpuLimits.SafeFanMin;

    public string SpeedText => $"{(int)Math.Round(Speed)} %";
}

/// <summary>A live number of a card.</summary>
public sealed partial class GpuNumber(string label) : ObservableObject
{
    public string Label => label;

    [ObservableProperty]
    public partial string Value { get; set; } = "–";
}

/// <summary>A card of the Graphics page: its facts, its live numbers, its settings (NVIDIA only).</summary>
public sealed partial class GpuPanel : ObservableObject
{
    private readonly GraphicsViewModel _owner;
    private readonly INvmlCard? _nvml;

    public GpuPanel(GraphicsViewModel owner, GpuCard card, INvmlCard? nvml, GpuTuner? tuner)
    {
        (_owner, Card, _nvml, Tuner) = (owner, card, nvml, tuner);
        if (tuner is { Limits.Any: true }) Show(tuner.Current());
        ShowProfiles();
    }

    public const string Nothing = "Nothing";

    /// <summary>This card's saved profiles, by name.</summary>
    public ObservableCollection<string> Profiles { get; } = [];

    /// <summary>"Nothing", then the profiles: what the card gets at sign-in.</summary>
    public ObservableCollection<string> SignInChoices { get; } = [Nothing];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfile))]
    public partial string? Profile { get; set; }

    public bool HasProfile => Profile is not null;

    /// <summary>The name a new profile is saved under.</summary>
    [ObservableProperty]
    public partial string NewName { get; set; } = "";

    [ObservableProperty]
    public partial string SignIn { get; set; } = Nothing;

    private bool _quiet;

    partial void OnSignInChanged(string value)
    {
        if (!_quiet && value is not null) _ = _owner.SetSignInAsync(this, value);
    }

    /// <summary>The lists from the store, the picks kept where they still exist.</summary>
    internal void ShowProfiles()
    {
        _quiet = true;
        var store = _owner.Store;
        var names = store.Of(Card.InstanceId).Select(p => p.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        var picked = Profile;
        Profiles.Clear();
        foreach (var n in names) Profiles.Add(n);
        Profile = names.FirstOrDefault(n => n == picked) ?? names.FirstOrDefault();
        SignInChoices.Clear();
        SignInChoices.Add(Nothing);
        foreach (var n in names) SignInChoices.Add(n);
        SignIn = store.SignIn.TryGetValue(Card.InstanceId, out var s) && names.Contains(s) ? s : Nothing;
        _quiet = false;
    }

    public GpuCard Card { get; }
    public GpuTuner? Tuner { get; }
    public string Name => Card.Name;
    public string Vendor => Card.Vendor switch { GpuVendor.Nvidia => "NVIDIA", GpuVendor.Amd => "AMD", GpuVendor.Intel => "Intel", _ => "" };
    public bool HasVendor => Vendor.Length > 0;
    public IReadOnlyList<PcFact> Facts => Card.Facts;

    public bool HasNumbers => _nvml is not null;
    public IReadOnlyList<GpuNumber> Numbers { get; } = [new("Core clock"), new("Memory clock"), new("Temperature"), new("Power"), new("Fan"), new("Load"), new("Memory used"), new("Held back by")];

    public bool CanTune => Tuner is { Limits.Any: true };
    public bool HasPower => Tuner?.Limits.Power is not null;
    public bool HasClock => Tuner?.Limits.Clock is not null;
    public bool HasCore => Tuner?.Limits.Core is not null;
    public bool HasMemory => Tuner?.Limits.Memory is not null;
    public bool HasFan => Tuner?.Limits.Fan is not null;
    public double FanMin => Tuner?.Limits.Fan?.Min ?? 0;
    public double FanMax => Tuner?.Limits.Fan?.Max ?? 1;
    public double PowerMin => Tuner?.Limits.Power?.Min ?? 0;
    public double PowerMax => Tuner?.Limits.Power?.Max ?? 1;
    public double ClockMin => Tuner?.Limits.Clock?.Min ?? 0;
    public double ClockMax => Tuner?.Limits.Clock?.Max ?? 1;
    public double CoreMin => Tuner?.Limits.Core?.Min ?? 0;
    public double CoreMax => Tuner?.Limits.Core?.Max ?? 1;
    public double MemoryMin => Tuner?.Limits.Memory?.Min ?? 0;
    public double MemoryMax => Tuner?.Limits.Memory?.Max ?? 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PowerText))]
    public partial double Power { get; set; }

    [ObservableProperty]
    public partial bool LimitClock { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ClockText))]
    public partial double Clock { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoreText))]
    public partial double Core { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MemoryText))]
    public partial double Memory { get; set; }

    /// <summary>The fans at a set speed instead of the driver's.</summary>
    [ObservableProperty]
    public partial bool SetFan { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FanText))]
    public partial double Fan { get; set; }

    public string FanText => $"{(int)Math.Round(Fan)} %";

    /// <summary>A fan curve runs this card's fans (the fixed speed is off then).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FixedFanOpen))]
    public partial bool CurveOn { get; internal set; }

    public bool FixedFanOpen => !CurveOn;

    /// <summary>The curve's speeds at GpuFanCurve.Temperatures.</summary>
    public IReadOnlyList<GpuCurvePoint> CurvePoints { get; } = [.. GpuFanCurve.Temperatures.Select(t => new GpuCurvePoint(t))];

    public GpuFanCurve PickedCurve => GpuFanCurve.Of([.. CurvePoints.Select(p => (int)Math.Round(p.Speed))]);

    internal void ShowCurve(GpuFanCurve? curve)
    {
        CurveOn = curve is not null;
        if (Tuner is not null) Tuner.FansElsewhere = CurveOn;
        if (CurveOn) SetFan = false;
        for (var i = 0; i < CurvePoints.Count; i++) CurvePoints[i].Speed = new GpuFanCurve(curve?.Points ?? GpuFanCurve.Standard.Points).Speed(CurvePoints[i].Temp);
    }

    private static string Mhz(double v) => ((int)Math.Round(v)).ToString("+0;-0;0", CultureInfo.InvariantCulture) + " MHz";
    public string PowerText => $"{(int)Math.Round(Power)} W";
    public string ClockText => $"{(int)Math.Round(Clock)} MHz";
    public string CoreText => Mhz(Core);
    public string MemoryText => Mhz(Memory);

    /// <summary>What is in force now.</summary>
    [ObservableProperty]
    public partial string NowText { get; private set; } = "";

    /// <summary>What went wrong with the last change, or "".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; internal set; } = "";

    public bool HasError => Error.Length > 0;

    /// <summary>New settings are on and wait for Keep.</summary>
    [ObservableProperty]
    public partial bool Trying { get; internal set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TryText))]
    public partial int Seconds { get; internal set; }

    public string TryText => $"Keep these settings? Without an answer the earlier ones are back in {Seconds} seconds.";

    /// <summary>The settings as the sliders are.</summary>
    public GpuTuning Picked => new(HasPower ? (int)Math.Round(Power) : null, HasClock && LimitClock ? (int)Math.Round(Clock) : null,
        HasCore ? (int)Math.Round(Core) : null, HasMemory ? (int)Math.Round(Memory) : null) { Fan = HasFan && SetFan ? (int)Math.Round(Fan) : null };

    /// <summary>The sliders on these settings (kept within what they offer).</summary>
    internal void Show(GpuTuning t)
    {
        Slide(t);
        NowText = $"Now: {t.Text(Tuner!.Limits.Defaults)}";
    }

    /// <summary>Only the sliders on these settings.</summary>
    internal void Slide(GpuTuning t)
    {
        var l = Tuner!.Limits;
        if (l.Power is { } p) Power = p.Clamp(t.Power ?? l.PowerDefault);
        if (l.Clock is { } c)
        {
            LimitClock = t.MaxClock is not null;
            Clock = c.Clamp(t.MaxClock ?? c.Max);
        }
        if (l.Core is { } core) Core = core.Clamp(t.Core ?? 0);
        if (l.Memory is { } m) Memory = m.Clamp(t.Memory ?? 0);
        if (l.Fan is { } f)
        {
            SetFan = t.Fan is not null;
            Fan = f.Clamp(t.Fan ?? 60);
        }
    }

    /// <summary>The card's numbers, or null when it doesn't answer (off the UI thread).</summary>
    internal GpuReading? Read()
    {
        try { return _nvml?.Read(); }
        catch (InvalidOperationException) { return null; }
    }

    internal void Show(GpuReading? r)
    {
        string[] values = r is null ? ["–", "–", "–", "–", "–", "–", "–", "–"] :
        [
            r.CoreMhz is { } c ? $"{c} MHz" : "–", r.MemoryMhz is { } m ? $"{m} MHz" : "–", r.Temperature is { } t ? $"{t} °C" : "–",
            r.Watts is { } w ? $"{Math.Round(w)} W" : "–", r.Fan is { } f ? $"{f} %" : "–", r.Load is { } l ? $"{l} %" : "–",
            r is { UsedMb: { } used, TotalMb: { } total } ? $"{used} of {total} MB" : "–", r.Limit.Length > 0 ? r.Limit : "nothing",
        ];
        for (var i = 0; i < values.Length; i++) Numbers[i].Value = values[i];
    }

    [RelayCommand]
    private Task Try() => _owner.TryAsync(this);

    [RelayCommand]
    private void Keep() => _owner.Keep();

    [RelayCommand]
    private void Back() => _owner.Back();

    [RelayCommand]
    private void Defaults() => _owner.Defaults(this);

    [RelayCommand]
    private Task Restart() => _owner.RestartAsync(this);

    [RelayCommand]
    private void SaveProfile() => _owner.SaveProfile(this);

    [RelayCommand]
    private void UseCurve() => _owner.SetCurve(this, PickedCurve);

    [RelayCommand]
    private void StopCurve() => _owner.SetCurve(this, null);

    [RelayCommand]
    private Task UseProfile() => _owner.UseProfileAsync(this);

    [RelayCommand]
    private Task DeleteProfile() => _owner.DeleteProfileAsync(this);
}

/// <summary>
/// The Graphics page (native only): the graphics cards (GpuCards), an NVIDIA card's live numbers and settings (NVML).
/// New settings are only tried: after <see cref="TrySeconds"/> seconds without Keep the earlier ones are back, also when
/// the window is closed. Kept ones last until the PC restarts; nothing is ever set by itself, and no preset, One-click or
/// Guided step sets any. Profiles save the settings in force under a name; a card's sign-in profile is set by a
/// scheduled task at each sign-in (GpuSignIn), turned off by itself when the PC stops soon after.
/// </summary>
public sealed partial class GraphicsViewModel : ViewModelBase, INavigationAware
{
    public const int TrySeconds = 15;
    public const string Lead = "Your graphics cards: what they are, what they do now, and for NVIDIA cards, how they run.";
    public const string Warning = "Higher clocks can crash a game, the driver or Windows, and unsaved work is lost then. Each card takes different values: go up in small steps and test each one. AkariOS can't know what yours takes. Try these settings?";

    private readonly Engine _engine;
    private readonly IBackground _background;
    private readonly IDialogService _dialogs;
    private readonly ShellState _shell;
    private readonly ITimers _timers;
    private readonly GpuTryMarker _marker;
    private readonly ActivityLog _activity;
    private readonly Func<string> _exe;
    private readonly Action _startFans;
    private readonly Dictionary<uint, GpuTuner> _tuners = [];

    private IDisposable? _watch;
    private IDisposable? _count;
    private bool _reading;
    private bool _agreed;
    private bool _loading;
    private GpuPanel? _trying;
    private GpuTuning? _before;
    private BusyWork? _work;

    public GraphicsViewModel(Engine engine, IBackground background, IDialogService dialogs, ShellState shell, ITimers timers, GpuTryMarker marker, ActivityLog activity,
        GpuProfileStore store, Func<string>? exe = null, Action? startFans = null)
    {
        (_engine, _background, _dialogs, _shell, _timers, _marker, _activity) = (engine, background, dialogs, shell, timers, marker, activity);
        Store = store.Load();
        _exe = exe ?? (() => Environment.ProcessPath ?? "");
        _startFans = startFans ?? (() =>
        {
            // the curves' process: a second one ends at once (its mutex), so starting it again is harmless
            if (Environment.ProcessPath is { } self) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(self, GpuFanHost.Argument) { UseShellExecute = false, CreateNoWindow = true });
        });
        Title = NavTable.Graphics;
        LeftOpen = marker.Left;
        TurnedOff = Store.TurnedOff;
    }

    public const string SignInWarning = "These settings raise the card's clocks and will be set at every sign-in. If the PC stops within a minute after they are set, AkariOS turns sign-in settings off. Set them at sign-in?";

    /// <summary>The saved profiles and sign-in picks.</summary>
    public GpuProfileStore Store { get; }

    /// <summary>Why sign-in settings were turned off by themselves, or "".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTurnedOff))]
    public partial string TurnedOff { get; set; }

    public bool HasTurnedOff
    {
        get => TurnedOff.Length > 0;
        set { if (!value) TurnedOff = ""; }
    }

    public ObservableCollection<GpuPanel> Cards { get; } = [];

    /// <summary>The cards are read and there is none.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>MSI Afterburner runs: the two would overwrite each other.</summary>
    [ObservableProperty]
    public partial bool AfterburnerOpen { get; private set; }

    /// <summary>The last try of new settings didn't end (AkariOS or the PC stopped).</summary>
    [ObservableProperty]
    public partial bool LeftOpen { get; set; }

    /// <summary>A change runs or waits for Keep: the page's buttons are off.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFree))]
    public partial bool IsBusy { get; private set; }

    public bool IsFree => !IsBusy;

    public void OnNavigatedTo(object? parameter)
    {
        if (Cards.Count == 0) Load();
        _watch ??= _timers.Every(TimeSpan.FromSeconds(1), ReadNumbers);
    }

    public void OnNavigatedFrom()
    {
        _watch?.Dispose();
        _watch = null;
    }

    private sealed record Found(IReadOnlyList<(GpuCard Card, INvmlCard? Nvml, GpuTuner? Tuner)> Cards, bool Afterburner);

    private void Load()
    {
        if (_loading) return;
        _loading = true;
        _background.Run(Find, r =>
        {
            _loading = false;
            var found = r as Found ?? new Found([], false);
            Cards.Clear();
            foreach (var c in found.Cards)
            {
                if (c.Tuner is not null) _tuners[c.Nvml!.Bus] = c.Tuner;
                var panel = new GpuPanel(this, c.Card, c.Nvml, c.Tuner);
                if (panel.HasFan) panel.ShowCurve(Store.Curves.TryGetValue(c.Card.InstanceId, out var curve) ? new GpuFanCurve(curve) : null);
                Cards.Add(panel);
            }
            AfterburnerOpen = found.Afterburner;
            IsEmpty = Cards.Count == 0;
            ReadNumbers();
        });
    }

    private Found Find()
    {
        var log = _engine.Log;
        T Read<T>(string what, Func<T> read, T none)
        {
            try { return read(); }
            catch (Exception e)
            {
                log.Write($"Warning: {what} could not be read ({e.Message})");
                return none;
            }
        }
        var cards = Read("the graphics cards", () => (_engine.Services.GpuAdapters?.All() ?? []).Select(GpuCard.From).OfType<GpuCard>().ToList(), []);
        var nvml = Read("the NVIDIA driver", () => _engine.Services.Nvml?.Cards() ?? [], []);
        var list = new List<(GpuCard, INvmlCard?, GpuTuner?)>();
        // the same PCI bus = the same card; two on one bus number (several PCI segments) are not told apart: no settings
        foreach (var (c, n) in GpuPairs.Match(cards, nvml))
        {
            var tuner = n is null ? null : _tuners.GetValueOrDefault(n.Bus) ?? Read<GpuTuner?>($"{c.Name}'s settings", () => new GpuTuner(n), null);
            list.Add((c, n, tuner));
        }
        return new Found(list, Read("the running programs", () => _engine.Services.Processes?.Running().Contains("MSIAfterburner", StringComparer.OrdinalIgnoreCase) ?? false, false));
    }

    // one read at a time: a driver that answers slowly is not asked again meanwhile
    private void ReadNumbers()
    {
        var panels = Cards.Where(c => c.HasNumbers).ToList();
        if (_reading || _loading || panels.Count == 0) return;
        _reading = true;
        _background.Run(() => panels.Select(p => p.Read()).ToList(), r =>
        {
            _reading = false;
            if (r is List<GpuReading?> all)
                for (var i = 0; i < panels.Count; i++) panels[i].Show(all[i]);
        });
    }

    // runs a change off the UI thread: "" or why it failed
    private void Change(Action change, Action<string> done) => _background.Run(() =>
    {
        try
        {
            change();
            return "";
        }
        catch (Exception e) { return e.Message; }
    }, r => done(r as string ?? "it could not be done"));

    private bool Refused(GpuPanel p)
    {
        p.Error = _shell.Locked ? "Wait until the running changes are done." : "";
        return IsBusy || p.HasError;
    }

    internal async Task TryAsync(GpuPanel p)
    {
        if (p.Tuner is not { } tuner || Refused(p)) return;
        var picked = p.Picked;
        if (tuner.Check(picked) is { Length: > 0 } bad)
        {
            p.Error = bad;
            return;
        }
        IsBusy = true;
        try
        {
            if (picked.Overclocks && !_agreed && !(_agreed = await _dialogs.ConfirmAsync("Overclock this card?", Warning, "Try them")))
            {
                IsBusy = false;
                return;
            }
            _marker.Begin(picked.Text(tuner.Limits.Defaults));
        }
        catch (Exception e)
        {
            IsBusy = false;
            p.Error = $"Nothing was changed: {e.Message}";
            return;
        }
        _work = _shell.Begin("Trying new graphics card settings");
        GpuTuning? before = null;
        Change(() =>
        {
            before = tuner.Current();
            tuner.SetChecked(picked);
        }, error =>
        {
            if (error.Length > 0)
            {
                _engine.Log.Write($"Failed: {p.Name}: {error}");
                p.Error = error;
                End(clearMarker: true);
                return;
            }
            (_trying, _before) = (p, before);
            p.Show(picked);
            p.Seconds = TrySeconds;
            p.Trying = true;
            _count = _timers.Every(TimeSpan.FromSeconds(1), Count);
        });
    }

    private void Count()
    {
        if (_trying is not { } p) return;
        if (--p.Seconds <= 0) Back();
    }

    /// <summary>Keep: the tried settings stay until the PC restarts.</summary>
    internal void Keep()
    {
        if (_trying is not { } p) return;
        var text = p.Tuner!.Current().Text(p.Tuner.Limits.Defaults);
        _engine.Log.Write($"Applied: {p.Name}: {text}");
        _activity.Add($"{p.Name}: {text}", NavTable.Graphics, 1, "gauge");
        _shell.Toast("Settings kept", $"{text}. Until the next restart of the PC.");
        End(clearMarker: true);
    }

    /// <summary>The settings before the try are back.</summary>
    internal void Back()
    {
        if (_trying is not { } p || _before is not { } before) return;
        Stop();
        Change(() => p.Tuner!.Set(before), error => Returned(p, before, error));
    }

    private void Returned(GpuPanel p, GpuTuning before, string error)
    {
        if (error.Length > 0)
        {
            _engine.Log.Write($"Failed: {p.Name}: the earlier settings: {error}");
            p.Error = $"The earlier settings are not back ({error}). Restart the PC to clear the new ones.";
        }
        else
        {
            _engine.Log.Write($"Reverted: {p.Name}: {before.Text(p.Tuner!.Limits.Defaults)}");
            p.Show(before);
        }
        End(clearMarker: error.Length == 0);
    }

    /// <summary>The window closes during a try: the earlier settings are back before it does.</summary>
    public void BackNow()
    {
        if (_trying is not { } p || _before is not { } before) return;
        Stop();
        var error = "";
        try { p.Tuner!.Set(before); }
        catch (Exception e) { error = e.Message; }
        Returned(p, before, error);
    }

    internal void Defaults(GpuPanel p)
    {
        if (p.Tuner is not { } tuner || Refused(p)) return;
        IsBusy = true;
        if (p.CurveOn) SetCurve(p, null);
        Change(tuner.Reset, error =>
        {
            p.Error = error;
            if (error.Length == 0)
            {
                p.Show(tuner.Limits.Defaults);
                LeftOpen = false;
                _engine.Log.Write($"Reverted: {p.Name}: the driver's own settings");
                _shell.Toast("The driver's own settings are back", p.Name);
            }
            End(clearMarker: error.Length == 0);
        });
    }

    internal async Task RestartAsync(GpuPanel p)
    {
        if (Refused(p) || _engine.Services.PnpUtil is not { } pnp) return;
        IsBusy = true;
        if (!await _dialogs.ConfirmAsync("Restart this graphics card?",
                $"{p.Name}'s driver stops and starts again: the screen goes black for a few seconds. Close games and programs that use the card first: they may stop working. Settings tried here are cleared.", "Restart card"))
        {
            IsBusy = false;
            return;
        }
        _work = _shell.Begin($"Restarting {p.Name}");
        ExeResult? result = null;
        Change(() =>
        {
            result = pnp.RestartDevice(p.Card.InstanceId);
            _engine.Services.Nvml?.Reset();
        }, error =>
        {
            var failed = error.Length > 0 ? error : result is { } r && !DeviceLists.Worked(r.ExitCode) ? DeviceLists.Reason(r) : "";
            p.Error = failed;
            if (failed.Length > 0) _engine.Log.Write($"Failed: restart {p.Name}: {failed}");
            else
            {
                _engine.Log.Write($"Restarted: {p.Name}");
                var restart = result?.ExitCode == 3010;
                _shell.Toast(restart ? "Restart the PC to finish" : "Graphics card restarted", p.Name, restart ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
                // the driver is back at its own settings
                _tuners.Clear();
                Cards.Clear();
            }
            End(clearMarker: false);
            if (failed.Length == 0) Load();
        });
    }

    /// <summary>Saves the settings in force under the panel's new name.</summary>
    internal void SaveProfile(GpuPanel p)
    {
        if (p.Tuner is not { } tuner || Refused(p)) return;
        try
        {
            var saved = Store.Save(p.Card.InstanceId, p.NewName, tuner.Current());
            p.NewName = "";
            p.ShowProfiles();
            p.Profile = saved.Name;
            var text = saved.Settings.Text(tuner.Limits.Defaults);
            _engine.Log.Write($"Saved: {p.Name}: profile {saved.Name} ({text})");
            _shell.Toast("Profile saved", $"{saved.Name}: {text}");
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { p.Error = e.Message; }
    }

    /// <summary>The sliders on the picked profile, then tried as any settings are.</summary>
    internal Task UseProfileAsync(GpuPanel p)
    {
        if (p.Tuner is null || p.Profile is not { } name || Store.Find(p.Card.InstanceId, name) is not { } profile || Refused(p)) return Task.CompletedTask;
        p.Slide(profile.Settings);
        return TryAsync(p);
    }

    internal async Task DeleteProfileAsync(GpuPanel p)
    {
        if (p.Profile is not { } name || Refused(p)) return;
        var signIn = Store.SignIn.TryGetValue(p.Card.InstanceId, out var s) && s == name;
        if (!await _dialogs.ConfirmAsync("Delete this profile?", $"{name} is deleted{(signIn ? ", and nothing is set at sign-in any more" : "")}. The settings in force stay.", "Delete")) return;
        try { Store.Delete(p.Card.InstanceId, name); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            p.Error = e.Message;
            return;
        }
        p.ShowProfiles();
        if (signIn) UpdateTask(p);
    }

    /// <summary>The card's sign-in profile ("Nothing" = none), then the task registered or removed.</summary>
    internal async Task SetSignInAsync(GpuPanel p, string choice)
    {
        var name = choice == GpuPanel.Nothing ? null : choice;
        if (name is not null && Store.Find(p.Card.InstanceId, name) is { Settings.Overclocks: true }
            && !await _dialogs.ConfirmAsync("Overclock at every sign-in?", SignInWarning, "Set at sign-in"))
        {
            p.ShowProfiles();
            return;
        }
        try { Store.SetSignIn(p.Card.InstanceId, name); }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            p.Error = e.Message;
            p.ShowProfiles();
            return;
        }
        TurnedOff = "";
        _engine.Log.Write(name is null ? $"Reverted: {p.Name}: nothing at sign-in" : $"Applied: {p.Name}: {name} at sign-in");
        UpdateTask(p);
    }

    /// <summary>The card's fan curve on (run now and at every sign-in) or off (the fans are the driver's again).</summary>
    internal void SetCurve(GpuPanel p, GpuFanCurve? curve)
    {
        if (curve is not null && Refused(p)) return;
        try { Store.SetCurve(p.Card.InstanceId, curve); }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            p.Error = e.Message;
            return;
        }
        p.ShowCurve(curve);
        if (curve is not null)
        {
            try { _startFans(); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { p.Error = $"The fan curve could not start: {e.Message}"; }
            _engine.Log.Write($"Applied: {p.Name}: fan curve ({curve.Text})");
            _shell.Toast("Fan curve on", $"{p.Name}: now and at every sign-in");
        }
        else _engine.Log.Write($"Reverted: {p.Name}: no fan curve");
        UpdateTask(p);
    }

    // one task for every card: there while any card has a sign-in profile or a fan curve
    private void UpdateTask(GpuPanel p)
    {
        if (_engine.Services.Tasks is not { } tasks) return;
        var wanted = Store.NeedsSignIn;
        var exe = _exe();
        Change(() =>
        {
            if (wanted) tasks.RegisterAtSignIn(GpuSignIn.TaskPath, GpuSignIn.TaskName, exe, GpuSignIn.Argument, 20,
                "AkariOS: sets the graphics card profiles picked on its Graphics cards page when you sign in.");
            else if (!tasks.Unregister(new ScheduledTask(Core.Machine.TaskScheduler.FolderOf(GpuSignIn.TaskPath), GpuSignIn.TaskName)))
                throw new InvalidOperationException("Windows keeps the sign-in task");
        }, error =>
        {
            if (error.Length == 0) return;
            _engine.Log.Write($"Failed: graphics card settings at sign-in: {error}");
            p.Error = wanted ? $"The sign-in task could not be made: {error}" : $"The sign-in task could not be removed: {error}";
        });
    }

    private void Stop()
    {
        _count?.Dispose();
        (_count, _trying, _before) = (null, null, null);
    }

    private void End(bool clearMarker)
    {
        if (clearMarker) _marker.End();
        foreach (var c in Cards) c.Trying = false;
        Stop();
        _shell.End(_work);
        _work = null;
        IsBusy = false;
    }
}
