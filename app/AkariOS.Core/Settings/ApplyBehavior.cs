namespace AkariOS.Core.Settings;

/// <summary>
/// What applying a setting requires from the user or triggers afterwards: confirmation, a sign-out or reboot,
/// a process/service restart, and Windows change notifications.
/// </summary>
public sealed record ApplyBehavior
{
    public bool RequiresConfirmation { get; init; }

    public bool RequiresReboot { get; init; }

    /// <summary>Sign-out notice used by regional format settings.</summary>
    public bool RequiresSignOut { get; init; }

    public RestartTarget? Restart { get; init; }

    public WindowsChange NotifyWindows { get; init; } = WindowsChange.None;

    public static ApplyBehavior None { get; } = new();
}

/// <summary>Notification kinds a setting can request; each member has a different cost.</summary>
[Flags]
public enum WindowsChange
{
    None = 0,

    /// <summary>Theme/appearance refresh; carries a payload and must be sent synchronously per top-level window.</summary>
    Appearance = 1 << 0,

    /// <summary>Makes the shell re-read desktop background values immediately.</summary>
    Desktop = 1 << 1,

    /// <summary>Matches the live Num Lock state to the saved value so sign-out does not overwrite the change.</summary>
    NumLock = 1 << 2,

    /// <summary>Generic WM_SETTINGCHANGE for values Explorer and open windows re-read when notified.</summary>
    Settings = 1 << 3,

    /// <summary>Named accessibility notice for scrollbar visibility and similar options.</summary>
    Accessibility = 1 << 4,
}

/// <summary>A process or service that should be restarted after a setting changes.</summary>
public abstract record RestartTarget
{
    public static bool IsExplorer(RestartTarget? target)
        => target is RestartProcess process && RestartProcess.NamesExplorer(process.Name);

    /// <summary>"intl" is the regional-settings broadcast, not a process.</summary>
    public static bool IsRegional(RestartTarget? target)
        => target is RestartProcess process && RestartProcess.IsRegional(process.Name);
}

/// <summary>Restarts a named process, or broadcasts the regional settings notice for "intl".</summary>
public sealed record RestartProcess(string Name) : RestartTarget
{
    public const string ExplorerName = "Explorer";

    public const string IntlName = "intl";

    public static bool NamesExplorer(string? name)
        => string.Equals(name, ExplorerName, StringComparison.OrdinalIgnoreCase);

    public static bool IsRegional(string? name)
        => string.Equals(name, IntlName, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Restarts a service; a trailing <c>*</c> or wildcard matches service names by substring.</summary>
public sealed record RestartService(string Name) : RestartTarget;
