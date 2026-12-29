using AkariOS.App.Shell;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A Choice's value in a card's dropdown, its label noting Recommended / Windows default.</summary>
public sealed record ChoiceItem(string Label, object? Value)
{
    public override string ToString() => Label;
}

/// <summary>
/// One settings card (New-AkariCatalogueCard): name, id, badges, description, marks, the State line, and its control:
/// a switch (Toggle), a dropdown (Choice) or a button (Action). One per Tweak, kept by <see cref="CatalogueViewModel"/>.
/// A change from the control goes to <c>changed</c> (Apply or Revert, a Choice value other than Recommended); the
/// control is set back from the State with no change coming of it.
/// </summary>
public sealed partial class TweakCardViewModel : ObservableObject
{
    // Performance Options > Visual Effects: Windows shows whether an effect is ON, while the effect Toggles
    // store the "off" state (Apply = off, Revert = Windows default on). These switches show the real Windows
    // checkbox state (on = effect enabled) and apply the matching direction. "visual-save-thumbnails" is a
    // normal positive toggle and is not in this set.
    private static readonly HashSet<string> VisualEffectOffTweaks =
    [
        "visual-animate-controls-off", "visual-minimize-animation-off", "visual-taskbar-animations-off",
        "visual-peek-off", "visual-menu-animation-off", "visual-tooltip-animation-off", "visual-menu-fade-off",
        "visual-cursor-shadow-off", "visual-window-shadows-off", "explorer-icons-only",
        "visual-selection-rectangle-off", "visual-drag-contents-off", "visual-combo-animation-off",
        "visual-font-smoothing-off", "visual-smooth-scroll-off", "visual-icon-shadows-off",
    ];

    // The AkariOS Visual Effects pick (Effects.psd1 AkariOff=false): these stay ON; all other effects are off.
    private static readonly HashSet<string> VisualEffectKeptOn =
    [
        "visual-animate-controls-off", "explorer-icons-only", "visual-selection-rectangle-off",
        "visual-drag-contents-off", "visual-font-smoothing-off",
    ];

    private readonly Action<TweakCardViewModel, TweakMode, object?> _changed;
    private bool _muted;
    private bool _isOn;
    private object? _selectedChoice;

    private bool IsVisualEffectToggle => IsToggle && Tweak.Category == "Visual effects" &&
                                         (VisualEffectOffTweaks.Contains(Tweak.Id) || Tweak.Id == "visual-save-thumbnails");
    private bool IsVisualEffectPositiveToggle => IsToggle && Tweak.Id == "visual-save-thumbnails";
    private bool IsVisualEffectNegative => IsVisualEffectToggle && !IsVisualEffectPositiveToggle;
    private bool VisualEffectDesiredOn => VisualEffectKeptOn.Contains(Tweak.Id);

    private bool VisualEffectActualOn => State switch
    {
        TweakState.Unknown => false,
        _ when IsVisualEffectNegative => State != TweakState.Optimized,
        _ => State == TweakState.Optimized,
    };

    private TweakMode VisualEffectMode(bool on) => IsVisualEffectNegative
        ? (on ? TweakMode.Revert : TweakMode.Apply)
        : (on ? TweakMode.Apply : TweakMode.Revert);

    /// <summary>The mode a section's Apply recommended uses: normal Tweaks Apply; Visual Effects switches move
    /// to whether AkariOS keeps the effect on (Revert) or off (Apply).</summary>
    public TweakMode ApplyRecommendedMode => IsVisualEffectToggle ? VisualEffectMode(VisualEffectDesiredOn) : TweakMode.Apply;

    public TweakCardViewModel(Tweak t, object? windowsDefault, Action<TweakCardViewModel, TweakMode, object?> changed)
    {
        Tweak = t;
        WindowsDefault = windowsDefault;
        _changed = changed;
        NotNative = Runner.NotNative(t);
        Choices = t.Choices.Select(c =>
        {
            var label = c.Label.Length > 0 ? c.Label : $"{c.Value}";
            if (RegistryEngine.Matches(c.Value, t.Recommended)) label += " (Recommended)";
            else if (RegistryEngine.Matches(c.Value, windowsDefault)) label += " (Windows default)";
            return new ChoiceItem(label, c.Value);
        }).ToList();
        Update();
    }

    public Tweak Tweak { get; }

    /// <summary>A Choice's Windows default on this PC.</summary>
    public object? WindowsDefault { get; }

    /// <summary>Why the native app can't change it yet (its control is off), or null.</summary>
    public string? NotNative { get; }

    public TweakState State { get; set; } = TweakState.Unknown;
    public object? Current { get; set; }
    public CatalogueBusy Busy { get; set; }

    /// <summary>Its State was read before: reading it again doesn't show.</summary>
    public bool Known { get; set; }

    /// <summary>Counts the changes asked for, so a State read before one is dropped.</summary>
    public int Changes { get; set; }
    public string Error { get; set; } = "";

    public string Name => Tweak.Name;

    /// <summary>The search's query on a results page ("" elsewhere): the view marks it in the name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameText))]
    public partial string Query { get; set; } = "";

    public Shell.Highlighted NameText => new(Name, Query);
    public string Id => Tweak.Id;

    /// <summary>The monochrome Fluent glyph for its Category (App rows get an install/removal glyph).</summary>
    public string Glyph => CategoryGlyphs.Of(Core.Tweaks.Catalogue.Placement(Tweak).Category);
    public string Description => Tweak.Description ?? "";
    public bool HasDescription => Description.Length > 0;
    public bool IsToggle => Tweak.Kind == TweakKind.Toggle;
    public bool IsChoice => Tweak.Kind == TweakKind.Choice;
    public bool IsAction => Tweak.Kind == TweakKind.Action;
    public string ButtonText => Tweak.Button;
    /// <summary>"What it changes": not for an Action, which has no values.</summary>
    public bool HasDetails => !IsAction;
    public bool IsAkariOS => Tweak.AkariOS;
    public string RiskBadge => Tweak.Risk is Risk.Caution or Risk.Advanced ? Tweak.Risk.ToString() : "";
    public bool HasRiskBadge => RiskBadge.Length > 0;
    public bool Reboots => Tweak.Reboot;
    public bool InSafeMode => Tweak.SafeMode;
    public bool IsNotNative => NotNative is not null;
    public string NotNativeText => NotNative is null ? "" : $"Not in the native app yet ({NotNative}): the PowerShell app can change it today.";
    public IReadOnlyList<ChoiceItem> Choices { get; }

    [ObservableProperty]
    public partial string StateLine { get; private set; } = "";

    /// <summary>The State line's tone: a failure, a change waiting for Safe Mode, or plain.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlainLine), nameof(ShowWarnLine), nameof(ShowErrorLine))]
    public partial LineTone Tone { get; private set; }

    public bool ShowPlainLine => Tone == LineTone.Plain && StateLine.Length > 0;
    public bool ShowWarnLine => Tone == LineTone.Warn;

    /// <summary>A quick toggle's row says its State only when the switch can't: a custom value, one that can't be read.</summary>
    public bool ShowQuickLine => ShowPlainLine && Busy == CatalogueBusy.None && State is (TweakState.Custom or TweakState.Unknown);
    public bool ShowErrorLine => Tone == LineTone.Error;

    // ---- the setting row's pill (Akari-Tool's look, ADR 0014): where the setting stands at rest

    /// <summary>Recommended (AkariOS's value), Windows default, Custom, or none (an Action, a State not read, busy).</summary>
    public SettingPill Pill
    {
        get
        {
            if (IsAction || Busy != CatalogueBusy.None || Tone != LineTone.Plain) return SettingPill.None;
            if (IsVisualEffectToggle)
            {
                if (State == TweakState.Unknown) return SettingPill.None;
                if (VisualEffectActualOn == VisualEffectDesiredOn) return SettingPill.Recommended;
                return State == TweakState.Default ? SettingPill.WindowsDefault : SettingPill.Custom;
            }
            return State switch
            {
                TweakState.Optimized => SettingPill.Recommended,
                TweakState.Default => SettingPill.WindowsDefault,
                TweakState.Custom => SettingPill.Custom,
                _ => SettingPill.None,
            };
        }
    }

    public bool HasPill => Pill != SettingPill.None;
    public bool IsRecommendedPill => Pill == SettingPill.Recommended;
    public bool IsDefaultPill => Pill == SettingPill.WindowsDefault;
    public bool IsCustomPill => Pill == SettingPill.Custom;

    /// <summary>A row's grey line: the State line only when no pill says it (busy, unknown).</summary>
    public bool ShowRowLine => ShowPlainLine && !HasPill;

    /// <summary>An AkariOS-tagged setting off AkariOS's value and safe to set with the others (the page's Apply
    /// recommended): not an Advanced or Safe Mode Tweak, nothing running, one the native app can change.</summary>
    public bool CanApplyRecommended => IsAkariOS && Pill is SettingPill.WindowsDefault or SettingPill.Custom
        && Tweak.Risk != Risk.Advanced && !Tweak.SafeMode && NotNative is null;

    [ObservableProperty]
    public partial bool IsEnabled { get; private set; } = true;

    /// <summary>A Toggle's switch: on = Optimized (Custom and Unknown show off; the State line says which).
    /// Visual Effects switches show the effect's real state (on = enabled), not the stored off Tweak's state.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (!SetProperty(ref _isOn, value) || _muted) return;
            if (IsVisualEffectToggle)
                _changed(this, VisualEffectMode(value), null);
            else
                _changed(this, value ? TweakMode.Apply : TweakMode.Revert, null);
        }
    }

    /// <summary>A Choice's dropdown: a <see cref="ChoiceItem"/>, or null for a value none of them is.</summary>
    public object? SelectedChoice
    {
        get => _selectedChoice;
        set
        {
            if (!SetProperty(ref _selectedChoice, value) || _muted || value is not ChoiceItem { Value: var v }) return;
            if (RegistryEngine.Matches(v, WindowsDefault)) _changed(this, TweakMode.Revert, null);
            else if (RegistryEngine.Matches(v, Tweak.Recommended)) _changed(this, TweakMode.Apply, null);
            else _changed(this, TweakMode.Apply, v);
        }
    }

    /// <summary>An Action's button.</summary>
    [RelayCommand]
    private void Run() => _changed(this, TweakMode.Apply, null);

    /// <summary>The State line and the control after a change of State, Busy, Error or the Safe Mode waiting list
    /// (Set-AkariCatalogueCard): a change waiting for Safe Mode shows what it will be.</summary>
    public void Update(SafeChange? pending = null)
    {
        if (Error.Length > 0)
        {
            StateLine = $"Failed: {Error}";
            Tone = LineTone.Error;
        }
        else
        {
            StateLine = Catalogue.StateText(Tweak, State, Busy, pending is not null);
            Tone = pending is not null ? LineTone.Warn : LineTone.Plain;
        }
        OnPropertyChanged(nameof(ShowPlainLine));
        OnPropertyChanged(nameof(ShowQuickLine));
        OnPropertyChanged(nameof(Pill));
        OnPropertyChanged(nameof(HasPill));
        OnPropertyChanged(nameof(IsRecommendedPill));
        OnPropertyChanged(nameof(IsDefaultPill));
        OnPropertyChanged(nameof(IsCustomPill));
        OnPropertyChanged(nameof(ShowRowLine));
        OnPropertyChanged(nameof(CanApplyRecommended));
        IsEnabled = Busy == CatalogueBusy.None && NotNative is null;
        _muted = true;
        try
        {
            if (IsToggle)
            {
                // set through the property: a switch the user just moved goes back when the change didn't happen
                var on = IsVisualEffectToggle
                    ? (pending is not null ? pending.Mode == VisualEffectMode(true) : VisualEffectActualOn)
                    : (pending is not null ? pending.Mode == TweakMode.Apply : State == TweakState.Optimized);
                _isOn = !on;
                IsOn = on;
            }
            else if (IsChoice)
            {
                var show = pending is null ? Current : pending.Value ?? (pending.Mode == TweakMode.Apply ? Tweak.Recommended : WindowsDefault);
                _selectedChoice = this;
                SelectedChoice = show is null ? null : Choices.FirstOrDefault(i => RegistryEngine.Matches(show, i.Value));
            }
        }
        finally { _muted = false; }
    }
}

public enum LineTone { Plain, Warn, Error }

/// <summary>A setting row's pill: where its value stands.</summary>
public enum SettingPill { None, Recommended, WindowsDefault, Custom }
