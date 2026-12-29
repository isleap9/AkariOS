using AkariOS.Core.Registry;

namespace AkariOS.Core.Settings;

/// <summary>
/// A fire-and-forget action attached to a state or to a one-shot Action setting. Effects never take part in
/// detection. Process-launching effects are routed to the asynchronous runner by <see cref="ApplyPlan"/>.
/// </summary>
public abstract record Effect
{
    public IReadOnlyList<BuildRange> AppliesTo { get; init; } = [];

    /// <summary>True when carrying the effect out launches a process and waits for it.</summary>
    public bool IsAsyncIo => this is ScriptEffect or RegContentEffect;
}

/// <summary>Account context the script is written for; carried for parity with the catalog declaration.</summary>
public enum RunContext
{
    System,
    User,
    SignInAfterSetup,
}

/// <summary>Runs a Windows PowerShell script in memory (encoded command).</summary>
public sealed record ScriptEffect(string Script, RunContext Run = RunContext.System) : Effect;

/// <summary>Imports registry content through reg.exe.</summary>
public sealed record RegContentEffect(string Content) : Effect;

/// <summary>Activates a power scheme, importing a predefined scheme that is not installed yet.</summary>
public sealed record PowerPlanEffect(string Guid) : Effect;

/// <summary>A live system parameter; the state's registry write is what persists and detects it.</summary>
public sealed record SystemParameterEffect(SystemParameter Parameter, bool On) : Effect;

/// <summary>Writes one registry value as a side effect without it taking part in detection.</summary>
public sealed record RegistryWriteEffect(string Path, string ValueName, RegistryValueType Kind, object Value) : Effect
{
    public bool IsGroupPolicy { get; init; }
}

/// <summary>Live animation / visual-feedback switches that Windows holds in memory until sign-in.</summary>
public enum SystemParameter
{
    MinimizeAnimation,
    DragFullWindows,
    FontSmoothing,
    ClientAreaAnimation,
    MenuAnimation,
    ComboBoxAnimation,
    ListBoxSmoothScrolling,
    SelectionFade,
    ToolTipAnimation,
    CursorShadow,
    DropShadow,
}
