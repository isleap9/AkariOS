namespace AkariOS.Core.Settings;

/// <summary>
/// One selectable state of a setting. <see cref="Label"/> is the stable identity (used by links, gates, requests
/// and persistence); <see cref="Caption"/> is what people read.
/// </summary>
public sealed record SettingState
{
    public required string Label { get; init; }

    /// <summary>Display text; falls back to <see cref="Label"/> when not set.</summary>
    public string? Caption { get; init; }

    public string? Description { get; init; }

    public string? Tooltip { get; init; }

    /// <summary>Shown on the card regardless of the selected state.</summary>
    public string? RiskWarning { get; init; }

    public IReadOnlyList<StateRole> Roles { get; init; } = [];

    public IReadOnlyDictionary<string, StateValue> Set { get; init; } = new Dictionary<string, StateValue>();

    /// <summary>Per-target overrides used on reset-to-default instead of <see cref="Set"/>.</summary>
    public IReadOnlyDictionary<string, StateValue>? ResetSet { get; init; }

    public IReadOnlyList<Effect> Effects { get; init; } = [];

    /// <summary>Answer state when no other state matches; at most one per setting.</summary>
    public bool IsFallback { get; init; }

    /// <summary>Detectable neutral state hidden from user choices.</summary>
    public bool IsDetectOnly { get; init; }

    /// <summary>Child setting states written as leaves when this state is applied.</summary>
    public IReadOnlyDictionary<string, string>? Controls { get; init; }

    /// <summary>Links fired by applying this state; a deactivation state declares none.</summary>
    public IReadOnlyList<Link> Links { get; init; } = [];

    public string DisplayCaption => Caption ?? Label;

    /// <summary>True when applying this state writes no values, runs no effects and has no reset writes.</summary>
    public bool WritesNothing => Set.Count == 0 && Effects.Count == 0 && ResetSet is null;

    public bool HasRole(RoleKind kind, PowerContext context = PowerContext.Always)
        => Roles.Any(role => role.Kind == kind && role.Context == context && role.AppliesTo.Count == 0);

    /// <summary>Build-aware role check so OS-divergent defaults resolve to the state that is default on this build.</summary>
    public bool HasRole(RoleKind kind, WinBuild build, PowerContext context = PowerContext.Always)
        => Roles.Any(role => role.Kind == kind && role.Context == context
                             && (role.AppliesTo.Count == 0 || role.AppliesTo.Any(range => range.Contains(build))));

    public bool HasRole(RoleKind kind, WinBuild? build, PowerContext context = PowerContext.Always)
        => build is { } value ? HasRole(kind, value, context) : HasRole(kind, context);
}

public sealed record Setting
{
    public const string CustomStateLabel = "custom";

    public required string Id { get; init; }

    public required Display Display { get; init; }

    /// <summary>Power contexts this setting is live in; defaults to always.</summary>
    public IReadOnlyList<PowerContext> Contexts { get; init; } = [PowerContext.Always];

    public IReadOnlyList<Target> Targets { get; init; } = [];

    public IReadOnlyList<SettingState> States { get; init; } = [];

    public Numeric? Numeric { get; init; }

    public TextBoxSpec? TextBox { get; init; }

    public ListSpec? List { get; init; }

    /// <summary>Typed custom fields for a selection's custom editor, one row per item.</summary>
    public IReadOnlyList<IReadOnlyList<FieldSpec>> Fields { get; init; } = [];

    /// <summary>Effects run on click for a stateless Action setting.</summary>
    public IReadOnlyList<Effect> Effects { get; init; } = [];

    /// <summary>Scripts for a custom value that no state describes.</summary>
    public IReadOnlyList<ScriptEffect> CustomStateScripts { get; init; } = [];

    /// <summary>Custom detector for dynamic settings (power plans, tasks, DNS, tray, ...).</summary>
    public IStateDetector? Detector { get; init; }

    /// <summary>Dynamic option source; its presence makes the setting a KeyedSelection.</summary>
    public OptionList? Options { get; init; }

    public Availability Availability { get; init; } = Availability.Everywhere;

    public ApplyBehavior Apply { get; init; } = ApplyBehavior.None;

    public string? UiParentId { get; init; }

    public StateGate? EnabledWhen { get; init; }

    public StateGate? VisibleWhen { get; init; }

    // AkariOS catalog placement and lifecycle metadata.

    public string Section { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public int Order { get; init; }

    public RiskLevel Risk { get; init; } = RiskLevel.Safe;

    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>A user preference: never recommended, excluded from profiles and bulk recommended.</summary>
    public bool IsPreference { get; init; }

    /// <summary>Named special handler for settings that need bespoke apply logic.</summary>
    public string? HandlerId { get; init; }


    public string? NonReversibleReason { get; init; }

    public string Name => Display.Name;

    public string Description => Display.Description;

    /// <summary>Derived from the setting's shape so it can never disagree with the engine.</summary>
    public ControlKind Control =>
        Options is not null ? ControlKind.KeyedSelection
        : Numeric is not null ? ControlKind.Slider
        : TextBox is not null ? ControlKind.TextBox
        : List is not null ? ControlKind.List
        : States.Count == 0 ? ControlKind.Action
        : TwoState.Matches(States, ControlKind.Toggle) ? ControlKind.Toggle
        : TwoState.Matches(States, ControlKind.CheckBox) ? ControlKind.CheckBox
        : ControlKind.Selection;

    /// <summary>Where a card starts when seeded by role.</summary>
    public SettingState? SeedState =>
        States.FirstOrDefault(state => state.HasRole(RoleKind.Recommended))
        ?? States.FirstOrDefault(state => state.HasRole(RoleKind.WindowsDefault));

    /// <summary>True when applying this setting would create Group Policy values.</summary>
    public bool WritesGroupPolicy =>
        Targets.OfType<RegTarget>().Any(target => !target.ReadOnly
            && (target.IsGroupPolicy || target.Paths.Any(RegTarget.IsPolicyPath)))
        || Effects.Concat(States.SelectMany(state => state.Effects))
            .OfType<RegistryWriteEffect>()
            .Any(effect => effect.IsGroupPolicy || RegTarget.IsPolicyPath(effect.Path));

    public SettingState? StateOf(string? label)
        => label is null ? null : States.FirstOrDefault(state => string.Equals(state.Label, label, StringComparison.OrdinalIgnoreCase));

    public SettingState? GetState(string label)
        => States.FirstOrDefault(state => string.Equals(state.Label, label, StringComparison.OrdinalIgnoreCase));

    public Target? TargetOf(string key)
        => Targets.FirstOrDefault(target => string.Equals(target.Key, key, StringComparison.Ordinal));
}

/// <summary>Helpers for Toggle and CheckBox settings, which share a two-state shape.</summary>
public static class TwoState
{
    public const string ToggleOn = "on";
    public const string ToggleOff = "off";
    public const string CheckOn = "checked";
    public const string CheckOff = "unchecked";

    public static bool Is(ControlKind kind) => kind is ControlKind.Toggle or ControlKind.CheckBox;

    public static string OnLabel(ControlKind kind)
        => kind == ControlKind.CheckBox ? CheckOn : ToggleOn;

    public static string OffLabel(ControlKind kind)
        => kind == ControlKind.CheckBox ? CheckOff : ToggleOff;

    public static string Label(ControlKind kind, bool on) => on ? OnLabel(kind) : OffLabel(kind);

    public static bool Matches(IReadOnlyList<SettingState> states, ControlKind kind)
        => states.Count == 2
           && states.Any(state => state.Label == OnLabel(kind))
           && states.Any(state => state.Label == OffLabel(kind));

    public static bool? GetRecommended(Setting setting, WinBuild build) => ForRole(setting, RoleKind.Recommended, build);

    public static bool? GetDefault(Setting setting, WinBuild build) => ForRole(setting, RoleKind.WindowsDefault, build);

    private static bool? ForRole(Setting setting, RoleKind role, WinBuild build)
    {
        var on = setting.States.FirstOrDefault(state => state.Label == OnLabel(setting.Control));
        if (on is not null && on.HasRole(role, build))
        {
            return true;
        }

        var off = setting.States.FirstOrDefault(state => state.Label == OffLabel(setting.Control));
        if (off is not null && off.HasRole(role, build))
        {
            return false;
        }

        return null;
    }
}
