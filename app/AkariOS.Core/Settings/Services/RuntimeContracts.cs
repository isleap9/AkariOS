using System.Diagnostics.CodeAnalysis;

namespace AkariOS.Core.Settings;

/// <summary>Outcome of an operation that can fail without throwing, such as an Explorer restart.</summary>
public sealed record OperationOutcome(bool Success, string Message)
{
    public static OperationOutcome Succeeded(string message = "") => new(true, message);

    public static OperationOutcome Failed(string message) => new(false, message);
}

/// <summary>Result of a restore-point attempt that may also have changed System Protection state.</summary>
public sealed record RestorePointOutcome(
    bool Success,
    string Message,
    DateTime? RestorePointDate = null,
    bool RestorePointCreated = false,
    bool TurnedOnSystemRestore = false);

/// <summary>Identity of the interactive desktop user relative to this elevated process.</summary>
public interface IInteractiveUserIdentity
{
    /// <summary>SID of the interactive logged-in user.</summary>
    string Sid { get; }

    /// <summary>True when this process runs elevated as a different user than the desktop user.</summary>
    bool IsOtsElevation { get; }
}

/// <summary>True while a bulk configuration import is running; restarts and pending registrations are deferred.</summary>
public interface IConfigImportState
{
    bool IsActive { get; }

    /// <summary>Records why a requested setting value could not be applied (for import summaries).</summary>
    void ReportNotApplied(string message)
    {
    }
}

/// <summary>
/// Settings that need an Explorer restart register here instead of killing the shell. Thread-safe: applies run
/// on background threads while the UI reads the pending list.
/// </summary>
public interface IPendingRestartService
{
    void Register(string settingId);

    bool IsPending { get; }

    /// <summary>A snapshot copy, never a live view of internal state.</summary>
    IReadOnlyCollection<string> PendingSettingIds { get; }

    /// <summary>Called only after a SUCCESSFUL Explorer restart, never before.</summary>
    void Clear();

    /// <summary>Raised with true when the first pending id registers and false when the set clears.</summary>
    event Action<bool>? Changed;
}

/// <summary>Coordinates broadcasts, process/service restarts and the pending-Explorer registration.</summary>
public interface IProcessRestartManager
{
    Task HandleProcessAndServiceRestartsAsync(Setting setting);

    Task FlushCoalescedRestartsAsync(IEnumerable<Setting> appliedSettings);

    /// <summary>Suppresses non-Explorer restarts so a bulk caller can flush one restart at the end.</summary>
    IDisposable SuppressRestarts();

    /// <summary>Broadcasts requested inside the scope go out once when the scope ends, carrying every notice.</summary>
    IDisposable CoalesceBroadcasts();
}

/// <summary>Restarts the Windows shell on explicit user action; single-flight and token-relaunched.</summary>
public interface IExplorerRestartService
{
    Task<OperationOutcome> RestartAsync(CancellationToken cancellationToken = default);

    void BroadcastShellRefresh();

    void BroadcastThemeRefresh();
}

/// <summary>Writes AC/DC power setting value indices to the active scheme and batches the commit.</summary>
public interface IPowerCfgApplier
{
    /// <summary>
    /// Writes one value index. A null <paramref name="scheme"/> means the active scheme, which is re-activated to
    /// commit; a named scheme is written without a commit. A DC write is skipped on a machine without a battery.
    /// </summary>
    bool WriteValueIndex(PowerCfgTarget target, PowerContext context, int value, Guid? scheme = null);

    /// <summary>Defers the active-scheme commit until the scope closes; one re-activation commits every write.</summary>
    IDisposable BeginBatch();
}

/// <summary>Activates a power scheme, importing a built-in or creating a custom one when it is not installed.</summary>
public interface IPowerPlanActivator
{
    Task<(bool Success, string ActivatedGuid)> EnsureActivatedAsync(
        string powerPlanGuid,
        string? planName = null,
        CancellationToken cancellationToken = default);

    Task<bool> SetActiveAsync(string powerPlanGuid, CancellationToken cancellationToken = default);
}

/// <summary>Reads power settings and installed schemes for detection and option lists.</summary>
public interface IPowerSettingsReader
{
    int? ReadValueIndex(PowerCfgTarget target, PowerContext context);

    string? ActivePlanGuid();

    IReadOnlyList<DynamicOption> InstalledPlans();

    void Invalidate();
}

/// <summary>Writes the DNS server list for every adapter and makes the DNS Client service re-read it.</summary>
public interface IDnsService
{
    bool SetDns(IReadOnlyList<DnsServer> servers);

    /// <summary>Servers currently configured on one adapter, IPv4 then IPv6, in order.</summary>
    IReadOnlyList<DnsServer> Read(string adapterId);
}

/// <summary>Current state and live changes of Windows-owned scheduled tasks.</summary>
public interface IScheduledTaskStateService
{
    /// <summary>Null when the task does not exist or cannot be read.</summary>
    bool? TaskEnabled(string taskPath);

    /// <summary>Batch read of several task paths, keyed by path.</summary>
    IReadOnlyDictionary<string, bool?> GetTasksEnabled(IReadOnlyCollection<string> taskPaths);

    bool SetTaskEnabled(string taskPath, bool enabled);
}

/// <summary>Live visual-feedback switches, message duration and desktop repaint calls.</summary>
public interface ISystemParametersControl
{
    bool ApplyLive(SystemParameter parameter, bool on);

    bool SetMessageDuration(int seconds);

    int? GetMessageDuration();

    /// <summary>Hands the wallpaper path to the shell with SPIF_SENDCHANGE (never persists the user's ini file).</summary>
    bool SendWallpaperChange(string path);

    bool SetBackgroundColor(uint colorRef);
}

/// <summary>Sets the desktop slideshow via the shell wallpaper COM object.</summary>
public interface ISlideshowSetter
{
    /// <summary>Starts a slideshow for the folder using the saved fit, interval and shuffle values.</summary>
    bool Set(string folder);

    /// <summary>The album the shell currently plays, or null when none is set.</summary>
    string? CurrentFolder();
}

/// <summary>Re-applies the desktop background after a broadcast or shell restart.</summary>
public interface IDesktopRefresher
{
    bool RefreshDesktop();
}

/// <summary>Append-only plain-text receipt log for applied changes.</summary>
public interface IChangeReceiptLog
{
    void LogSettingChange(string displayName, string? groupName, string before, string after);

    void LogSettingAction(string displayName, string? groupName);

    IDisposable BeginBatch(string header);

    string GetFilePath();
}

/// <summary>Creates a restore point, managing System Protection and reverting its own changes on cancel.</summary>
public interface ISystemBackupService
{
    Task<RestorePointOutcome> CreateRestorePointAsync(string? name = null, CancellationToken cancellationToken = default);

    /// <summary>Turns System Protection off for the system drive again (after a failed attempt that turned it on).</summary>
    Task TurnOffSystemRestoreAsync();
}

/// <summary>Runs Windows PowerShell scripts for script effects.</summary>
public interface IPowerShellRunner
{
    Task<string> RunScriptInMemoryAsync(string script, CancellationToken cancellationToken = default);

    Task<string> RunScriptAsync(string script, CancellationToken cancellationToken = default);

    Task<string> RunScriptFileAsync(string scriptPath, string arguments = "", CancellationToken cancellationToken = default);
}

/// <summary>Imports <c>.reg</c> content with reg.exe, targeting the interactive user's hive when elevated over it.</summary>
public interface IRegImportService
{
    Task RunRegImportAsync(string regContent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Live shell and desktop operations: process control, shell readiness probes, broadcasts, Num Lock sync and
/// desktop repaint. Implemented live in the Engine and faked in tests.
/// </summary>
public interface IWindowsUiService
{
    bool IsProcessRunning(string processName);

    void KillProcess(string processName);

    bool KillProcessAndWait(string processName, int timeoutMs);

    /// <summary>True when the taskbar window exists; fails closed on a probe error.</summary>
    bool IsShellWindowAlive();

    /// <summary>True when the taskbar and its notification/rebar bands have finished initializing.</summary>
    bool IsShellReady();

    /// <summary>Asks Explorer to exit gracefully and waits for it; false means the caller must terminate it.</summary>
    bool TryGracefulShellExit(int timeoutMs);

    void BroadcastShellRefresh();

    void BroadcastThemeRefresh();

    void BroadcastAccessibilitySettingChange();

    void BroadcastRegionalSettingChange();

    void BroadcastEnvironmentChange();

    void MatchNumLockToSavedValue();
}

/// <summary>Launches processes as the interactive shell user so elevated relaunches never start at high integrity.</summary>
public interface IInteractiveProcessLauncher
{
    /// <summary>Captures the live shell user's token; null when it could not be captured.</summary>
    IShellRelaunchToken? CaptureShellToken();

    /// <summary>Launches a process as the interactive user, falling back to a shell launch when no token exists.</summary>
    void LaunchPartiallyElevatedFallback(string fileName, string arguments = "");
}

/// <summary>An impersonation token harvested from the live shell process.</summary>
public interface IShellRelaunchToken : IDisposable
{
    bool TryLaunch(string fileName, string arguments = "");
}

public sealed record LaunchedProcessResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>Runs a process with captured output. Implemented live by the Engine launcher and faked in tests.</summary>
public interface IProcessLauncher
{
    Task<LaunchedProcessResult> RunAsync(
        string fileName,
        string arguments,
        string? standardInput = null,
        CancellationToken cancellationToken = default);
}
/// <summary>Battery presence probe used to skip DC writes and battery-only settings.</summary>
public interface IHardwareProbe
{
    /// <summary>True for a battery-equipped machine, false when none is present, null when unknown.</summary>
    bool? HasBattery();
}