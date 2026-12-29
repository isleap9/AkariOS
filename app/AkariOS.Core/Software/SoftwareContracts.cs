using AkariOS.Core.Settings;

namespace AkariOS.Core.Software;

/// <summary>Live install state of a software entry.</summary>
public enum SoftwareInstallState
{
    Unknown,
    Installed,
    /// <summary>Provisioned for new accounts but not installed for the signed-in user.</summary>
    PartiallyInstalled,
    NotInstalled,
}

/// <summary>Detected state of one software entry.</summary>
public sealed record SoftwareState(
    SoftwareItem Item,
    SoftwareInstallState State,
    bool KeptRemoved = false,
    string? InstalledVersion = null,
    string? AvailableVersion = null)
{
    public bool Installed => State == SoftwareInstallState.Installed;

    public bool UpdateAvailable => !string.IsNullOrEmpty(AvailableVersion) && SoftwareVersion.IsUpdate(AvailableVersion, InstalledVersion);
}

/// <summary>Progress update from a software operation.</summary>
public sealed record SoftwareProgress(string ItemId, string Status, int? Percent = null, string? Detail = null);

/// <summary>Outcome of one software operation (install, uninstall, update, reinstall).</summary>
public sealed record SoftwareOperationResult(bool Success, string Message = "", bool Deferred = false)
{
    public static SoftwareOperationResult Ok(string message = "") => new(true, message);

    public static SoftwareOperationResult Fail(string message) => new(false, message);

    public static SoftwareOperationResult Defer(string message = "") => new(true, message, true);
}

public sealed record SoftwareItemFailure(string ItemId, string Message);

/// <summary>Outcome of removing a batch of Windows-tab entries.</summary>
public sealed record SoftwareRemovalOutcome(
    IReadOnlyList<string> RemovedItemIds,
    IReadOnlyList<SoftwareItemFailure> Failed,
    IReadOnlyList<string> Messages,
    bool Deferred = false)
{
    public bool Success => Failed.Count == 0 && !Deferred;
}

/// <summary>Result of reading the machine's AppX, capability, feature and package inventory.</summary>
public sealed record AppxInventorySnapshot(
    IReadOnlySet<string> InstalledPackages,
    IReadOnlySet<string> ProvisionedPackages,
    IReadOnlySet<string> InstalledCapabilities,
    IReadOnlyDictionary<string, string> OptionalFeatureStates,
    IReadOnlyList<StorePackage> StorePackages)
{
    public static AppxInventorySnapshot Empty { get; } = new(
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        []);
}

/// <summary>Runs an allow-listed executable with an argument list and optional line-by-line output callbacks.</summary>
public interface IStreamingProcessRunner
{
    Task<LaunchedProcessResult> RunAsync(
        string fileName,
        string arguments,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Reads the installed AppX packages, Store packages, capabilities and optional feature states.</summary>
public interface IAppxInventory
{
    Task<AppxInventorySnapshot> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>Registers or removes the keep-removed scheduled tasks.</summary>
public interface IRemovalTaskRegistrar
{
    Task<bool> RegisterAsync(RemovalTaskSpec task, CancellationToken cancellationToken = default);

    Task<bool> RemoveAsync(string taskName, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string taskName, CancellationToken cancellationToken = default);
}

/// <summary>Definition of one scheduled task that runs a removal script.</summary>
public sealed record RemovalTaskSpec(string TaskName, string ScriptPath, bool RunAtStartup);

/// <summary>Manages Windows-tab entries: removal scripts + keep-removed tasks, reinstall, status.</summary>
public interface IWindowsAppManager
{
    Task<AppxInventorySnapshot> ReadInventoryAsync(CancellationToken cancellationToken = default);

    Task<SoftwareRemovalOutcome> RemoveAsync(
        IReadOnlyList<SoftwareItem> items,
        bool keepRemoved,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> ReinstallAsync(
        SoftwareItem item,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<string>> GetKeptRemovedItemIdsAsync(CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> StopKeepingRemovedAsync(SoftwareItem item, CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> RepairKeepRemovedTasksAsync(CancellationToken cancellationToken = default);
}

/// <summary>WinGet package operations (bundled CLI + COM installed walk).</summary>
public interface IWinGetService
{
    string? ExecutablePath { get; }

    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WinGetInstalledPackage>> GetInstalledPackagesAsync(bool refresh = false, CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> InstallAsync(
        SoftwareItem item,
        bool useStoreSource,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UninstallAsync(
        string packageId,
        string? source = null,
        InstallScope scope = InstallScope.Default,
        Action<string>? onOutputLine = null,
        Action<WinGetProgress>? onProgress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UpgradeAsync(
        string packageId,
        string? source = null,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UpgradeAllAsync(
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> SearchAsync(string query, CancellationToken cancellationToken = default);
}

/// <summary>Chocolatey detection, bootstrap and package operations.</summary>
public interface IChocolateyService
{
    string? ExecutablePath { get; }

    Task<bool> IsInstalledAsync(bool refresh = false, CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> InstallChocolateyAsync(
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> InstallPackageAsync(
        string packageId,
        string displayName,
        InstallArchitecture architecture = InstallArchitecture.Default,
        bool interactive = false,
        Func<Task<bool>>? confirmIgnoreChecksums = null,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UninstallPackageAsync(
        string packageId,
        string displayName,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UpgradePackageAsync(
        string packageId,
        string displayName,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChocolateyPackage>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, string>?> GetOutdatedAsync(CancellationToken cancellationToken = default);
}

/// <summary>Scans installed programs and Store packages and performs Win32 / catalog uninstalls.</summary>
public interface IInstalledAppsService
{
    Task<InstalledAppsScan> ScanAsync(bool refresh = false, CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UninstallAsync(
        InstalledApp app,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default);

    Task<SoftwareOperationResult> UpdateAsync(
        InstalledApp app,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Resolves an icon file for a software entry (installed logo, icon pack, bundled, null = glyph).</summary>
public interface IAppIconService
{
    Task<string?> ResolveIconPathAsync(SoftwareItem item, bool isInstalled, CancellationToken cancellationToken = default);
}

/// <summary>One installed AppX package as reported by the native package manager.</summary>
public sealed record NativePackageInfo(
    string Name,
    string FullName,
    string FamilyName,
    bool IsFramework = false,
    bool IsResource = false,
    bool IsSystem = false,
    string? DisplayName = null,
    string? Publisher = null,
    string? Version = null);

/// <summary>A provisioned AppX package: what every new account on this PC gets.</summary>
public sealed record ProvisionedPackageInfo(string Name, string FamilyName);

public sealed record NativePackageInventory(IReadOnlyList<NativePackageInfo> Installed, IReadOnlyList<ProvisionedPackageInfo> Provisioned)
{
    public static NativePackageInventory Empty { get; } = new([], []);
}

/// <summary>
/// Native Store package inspection and removal (Windows.Management.Deployment.PackageManager): every user's installed
/// packages, provisioned packages, removal for all users and deprovisioning. Replaces PowerShell cmdlet scripts (D-028).
/// </summary>
public interface IPackageManager
{
    Task<NativePackageInventory> ReadAsync(string? interactiveSid, CancellationToken cancellationToken = default);

    /// <summary>Removes one installed package for every user; null on success, otherwise Windows' error text.</summary>
    Task<string?> RemoveForAllUsersAsync(NativePackageInfo package, CancellationToken cancellationToken = default);

    /// <summary>Removes the provisioned copy so new accounts do not get the app back; null on success.</summary>
    Task<string?> DeprovisionAsync(ProvisionedPackageInfo provisioned, CancellationToken cancellationToken = default);
}

/// <summary>Stops running processes by name (native helper used before uninstallers and file cleanup).</summary>
public interface IProcessController
{
    void StopProcesses(IEnumerable<string> names);
}

/// <summary>
/// Native removal steps for the Windows-tab entries: AppX packages (remove for all users, deprovision), capabilities
/// and optional features (DISM cmdlets), OneNote's uninstaller, the Game Bar protocol redirect, and the dedicated
/// Edge / EdgeUpdate / WebView2 and OneDrive flows. Implemented in Engine; orchestrated by <see cref="IWindowsAppManager"/>.
/// </summary>
public interface IWindowsAppRemover
{
    /// <summary>Removes the standard entries (packages, capabilities, features, OneNote); returns per-entry failures (empty = all done).</summary>
    Task<IReadOnlyList<SoftwareItemFailure>> RemoveStandardAsync(
        IReadOnlyList<SoftwareItem> items,
        AppxInventorySnapshot snapshot,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>Edge (and, when <paramref name="removeWebView2"/>, EdgeUpdate + WebView2): uninstaller, policies and cleanup.</summary>
    Task<SoftwareOperationResult> RemoveEdgeAsync(
        bool removeWebView2,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>OneDrive for the interactive user and the per-machine copy, its tasks, shortcuts and folders.</summary>
    Task<SoftwareOperationResult> RemoveOneDriveAsync(
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
