using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog;

/// <summary>Short constructors shared by the built-in catalog definitions. Data only; no OS access.</summary>
public static class H
{
    public static ApplyBehavior Apply(
        WindowsChange notify = WindowsChange.None,
        bool confirm = false,
        bool reboot = false,
        bool signOut = false,
        string? restartProcess = null,
        string? restartService = null)
        => new()
        {
            RequiresConfirmation = confirm,
            RequiresReboot = reboot,
            RequiresSignOut = signOut,
            Restart = restartProcess is not null
                ? new RestartProcess(restartProcess)
                : restartService is not null ? new RestartService(restartService) : null,
            NotifyWindows = notify,
        };

    /// <summary>Registry value target with an explicit target key, path, value name and type.</summary>
    public static RegTarget Reg(string key, string path, string? valueName, RegistryValueType type = RegistryValueType.DWord)
        => new(key, [path], valueName, type) { IsGroupPolicy = valueName is not null && AkariOS.Core.Settings.RegTarget.IsPolicyPath(path) };

    /// <summary>Registry value mirrored to several paths (the first present value decides detection).</summary>
    public static RegTarget Reg(string key, string[] paths, string? valueName, RegistryValueType type = RegistryValueType.DWord)
        => new(key, paths, valueName, type) { IsGroupPolicy = valueName is not null && paths.Any(AkariOS.Core.Settings.RegTarget.IsPolicyPath) };

    public static RegTarget ReadOnly(this RegTarget target) => target with { ReadOnly = true };

    public static RegTarget ApplyOnly(this RegTarget target) => target with { ApplyOnly = true };

    public static RegTarget From(this RegTarget target, OptionValue part) => target with { From = part };

    public static RegTarget Policy(this RegTarget target, bool value) => target with { IsGroupPolicy = value };

    public static RegTarget Overrides(this RegTarget target) => target with { Overrides = true };

    public static RegTarget OnBuilds(this RegTarget target, params BuildRange[] builds) => target with { AppliesTo = builds };

    public static StateRole Def { get; } = StateRole.WindowsDefault;

    public static StateRole Rec { get; } = StateRole.Recommended;

    public static StateRole DefContext(PowerContext context) => new(RoleKind.WindowsDefault, context);

    public static StateRole RecContext(PowerContext context) => new(RoleKind.Recommended, context);

    public static StateRole DefOn(params BuildRange[] builds) => new(RoleKind.WindowsDefault) { AppliesTo = builds };

    public static StateRole RecOn(params BuildRange[] builds) => new(RoleKind.Recommended) { AppliesTo = builds };

    public static Link Requires(string otherId, string requiredState, bool reverseCascade = true, bool force = false)
        => new(otherId, LinkKind.Requires, requiredState) { ReverseCascade = reverseCascade, Force = force };

    public static Link Enables(string otherId, string requiredState, bool reverseCascade = false, bool force = false)
        => new(otherId, LinkKind.Enables, requiredState) { ReverseCascade = reverseCascade, Force = force };

    public static StateGate When(string otherId, params string[] states) => new(otherId, states);

    public static SettingState St(
        string label,
        string? caption,
        (string Key, StateValue Value)[] set,
        StateRole[]? roles = null,
        bool fallback = false,
        bool detectOnly = false,
        string? riskWarning = null,
        string? tooltip = null,
        string? description = null,
        IReadOnlyDictionary<string, StateValue>? resetSet = null,
        IReadOnlyDictionary<string, string>? controls = null,
        Link[]? links = null,
        Effect[]? effects = null)
        => new()
        {
            Label = label,
            Caption = caption,
            Set = set.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Roles = roles ?? [],
            IsFallback = fallback,
            IsDetectOnly = detectOnly,
            RiskWarning = riskWarning,
            Tooltip = tooltip,
            Description = description,
            ResetSet = resetSet,
            Controls = controls,
            Links = links ?? [],
            Effects = effects ?? [],
        };

    /// <summary>State with an empty value map (used for fallback / detect-only states and keyed/action settings).</summary>
    public static SettingState St(
        string label,
        string? caption,
        StateRole[]? roles = null,
        bool fallback = false,
        bool detectOnly = false,
        string? riskWarning = null,
        string? tooltip = null,
        string? description = null,
        IReadOnlyDictionary<string, StateValue>? resetSet = null,
        IReadOnlyDictionary<string, string>? controls = null,
        Link[]? links = null,
        Effect[]? effects = null)
        => St(label, caption, [], roles, fallback, detectOnly, riskWarning, tooltip, description, resetSet, controls, links, effects);

    /// <summary>Full setting constructor used by every built-in catalog entry.</summary>
    public static Setting S(
        string id,
        string name,
        string description,
        string? group,
        string category,
        SettingState[] states,
        Target[]? targets = null,
        string section = "customize",
        int order = 0,
        bool preference = false,
        RiskLevel risk = RiskLevel.Safe,
        ApplyBehavior? apply = null,
        string[]? tags = null,
        Numeric? numeric = null,
        TextBoxSpec? textBox = null,
        ListSpec? list = null,
        IReadOnlyList<IReadOnlyList<FieldSpec>>? fields = null,
        OptionList? options = null,
        IStateDetector? detector = null,
        Availability? availability = null,
        IReadOnlyList<Effect>? effects = null,
        IReadOnlyList<ScriptEffect>? customStateScripts = null,
        string? uiParentId = null,
        StateGate? enabledWhen = null,
        StateGate? visibleWhen = null,
        string? handlerId = null,
        string? nonReversibleReason = null,
        IReadOnlyList<PowerContext>? contexts = null,
        string? addedInVersion = null,
        bool compactChildren = false,
        OptionTiles tiles = OptionTiles.None,
        IReadOnlyDictionary<string, string>? crossGroupChildSettings = null,
        string? glyph = null)
        => new()
        {
            Id = id,
            Display = new Display
            {
                Name = name,
                Description = description,
                GroupName = group,
                Glyph = glyph,
                IsSubjectivePreference = preference,
                AddedInVersion = addedInVersion,
                CompactChildren = compactChildren,
                Tiles = tiles,
                CrossGroupChildSettings = crossGroupChildSettings,
            },
            Contexts = contexts ?? [PowerContext.Always],
            Targets = targets ?? [],
            States = states,
            Numeric = numeric,
            TextBox = textBox,
            List = list,
            Fields = fields ?? [],
            Effects = effects ?? [],
            CustomStateScripts = customStateScripts ?? [],
            Detector = detector,
            Options = options,
            Availability = availability ?? Availability.Everywhere,
            Apply = apply ?? ApplyBehavior.None,
            UiParentId = uiParentId,
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Section = section,
            Category = category,
            Order = order,
            Risk = risk,
            Tags = tags ?? [],
            IsPreference = preference,
            HandlerId = handlerId,
            NonReversibleReason = nonReversibleReason,
        };

    public static Availability Avail(
        int? min = null,
        int? max = null,
        bool advanced = false,
        bool existence = false,
        params HardwareRequirement[] hardware)
    {
        BuildRange[] builds = (min, max) switch
        {
            ({ } low, { } high) => [BuildRange.Between(low, high)],
            ({ } low, null) => [BuildRange.AtLeast(low)],
            (null, { } high) => [BuildRange.AtMost(high)],
            _ => [],
        };
        return new Availability
        {
            Builds = builds,
            Hardware = hardware,
            RequiresAdvancedUnlock = advanced,
            ValidatesExistence = existence,
        };
    }

    public static Effect Script(string script) => new ScriptEffect(script);

    public static Effect RegContent(string content) => new RegContentEffect(content);

    public static Effect PowerPlan(string guid) => new PowerPlanEffect(guid);

    public static Effect SysParam(SystemParameter parameter, bool on) => new SystemParameterEffect(parameter, on);

    public static Effect RegistryWrite(string path, string valueName, RegistryValueType kind, object value)
        => new RegistryWriteEffect(path, valueName, kind, value) { IsGroupPolicy = RegTarget.IsPolicyPath(path) };

    public static Effect On(ScriptEffect effect, params BuildRange[] builds) => effect with { AppliesTo = builds };
}
