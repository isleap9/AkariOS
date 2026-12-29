using System.Globalization;
using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Software;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Scans installed programs (Uninstall registry), Store packages, WinGet and Chocolatey state into one list, and
/// uninstalls or updates entries through allow-listed routes. Every external command goes through
/// <see cref="IStreamingProcessRunner"/> with an argument list; registry strings are parsed and rejected when unsafe.
/// </summary>
public sealed class InstalledAppsService : IInstalledAppsService
{
    public const string MachineUninstallKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    public const string Machine32UninstallKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    public const string UserUninstallKey = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly HashSet<string> UpdateReleaseTypes = new(StringComparer.OrdinalIgnoreCase) { "Update", "Hotfix", "Security Update", "Service Pack" };

    private readonly IRegistryAccess _registry;
    private readonly IAppxInventory _inventory;
    private readonly IWinGetService _winGet;
    private readonly IChocolateyService _choco;
    private readonly SoftwareCatalog _catalog;
    private readonly IStreamingProcessRunner _runner;
    private readonly IAkariLogService _log;
    private readonly string? _interactiveSid;
    private readonly string _powershellPath;
    private readonly string _systemRoot;
    private InstalledAppsScan? _cached;

    public InstalledAppsService(
        IRegistryAccess registry,
        IAppxInventory inventory,
        IWinGetService winGet,
        IChocolateyService choco,
        SoftwareCatalog catalog,
        IStreamingProcessRunner runner,
        IAkariLogService log,
        string? interactiveSid = null,
        string? systemRoot = null)
    {
        _registry = registry;
        _inventory = inventory;
        _winGet = winGet;
        _choco = choco;
        _catalog = catalog;
        _runner = runner;
        _log = log;
        _interactiveSid = interactiveSid;
        _systemRoot = systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        _powershellPath = Path.Combine(_systemRoot, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    public void Invalidate() => _cached = null;

    public async Task<InstalledAppsScan> ScanAsync(bool refresh = false, CancellationToken cancellationToken = default)
    {
        if (!refresh && _cached is not null)
        {
            return _cached;
        }

        var programs = ReadPrograms();
        var snapshot = await _inventory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var winGetAvailable = await _winGet.IsAvailableAsync(cancellationToken).ConfigureAwait(false);
        var winGetPackages = winGetAvailable ? await _winGet.GetInstalledPackagesAsync(refresh, cancellationToken).ConfigureAwait(false) : [];

        var chocoInstalled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyDictionary<string, string>? chocoOutdated = null;
        if (await _choco.IsInstalledAsync(refresh, cancellationToken).ConfigureAwait(false))
        {
            foreach (var package in await _choco.GetInstalledPackagesAsync(cancellationToken).ConfigureAwait(false))
            {
                chocoInstalled.Add(package.Id);
            }

            chocoOutdated = await _choco.GetOutdatedAsync(cancellationToken).ConfigureAwait(false);
        }

        var scan = InstalledAppsBuilder.Build(programs, snapshot.StorePackages, winGetPackages, chocoInstalled, chocoOutdated, _catalog, updatesKnown: winGetAvailable);
        _cached = scan;
        return scan;
    }

    /// <summary>Reads listed programs from the three Uninstall roots.</summary>
    public IReadOnlyList<UninstallRegistryEntry> ReadPrograms()
    {
        var entries = new List<UninstallRegistryEntry>();
        foreach (var (root, perUser) in new[] { (MachineUninstallKey, false), (Machine32UninstallKey, false), (UserUninstallKey, true) })
        {
            IReadOnlyList<string> subKeys;
            try
            {
                subKeys = _registry.GetSubKeyNames(root);
            }
            catch (Exception ex)
            {
                _log.Warning($"Could not read Uninstall root {root}: {ex.Message}");
                continue;
            }

            foreach (var subKey in subKeys)
            {
                var keyPath = root + "\\" + subKey;
                try
                {
                    var entry = ReadEntry(keyPath, subKey, perUser);
                    if (entry is not null && entry.IsListed)
                    {
                        entries.Add(entry);
                    }
                }
                catch (Exception ex)
                {
                    _log.Warning($"Skipped Uninstall entry {subKey}: {ex.Message}");
                }
            }
        }

        return entries;
    }

    private UninstallRegistryEntry? ReadEntry(string keyPath, string keyName, bool perUser)
    {
        var displayName = AsString(_registry.GetValue(keyPath, "DisplayName"));
        var uninstall = AsString(_registry.GetValue(keyPath, "UninstallString"));
        if (string.IsNullOrWhiteSpace(displayName) && string.IsNullOrWhiteSpace(uninstall))
        {
            return null;
        }

        var releaseType = AsString(_registry.GetValue(keyPath, "ReleaseType"));
        var parentKey = AsString(_registry.GetValue(keyPath, "ParentKeyName"));

        return new UninstallRegistryEntry(keyName, perUser, (displayName ?? "").Trim(), (uninstall ?? "").Trim())
        {
            IsSystemComponent = AsInt(_registry.GetValue(keyPath, "SystemComponent")) == 1,
            IsUpdate = (!string.IsNullOrEmpty(releaseType) && UpdateReleaseTypes.Contains(releaseType)) || !string.IsNullOrEmpty(parentKey),
            Publisher = AsString(_registry.GetValue(keyPath, "Publisher")),
            Version = AsString(_registry.GetValue(keyPath, "DisplayVersion")),
            InstalledOn = ParseInstallDate(AsString(_registry.GetValue(keyPath, "InstallDate"))),
            SizeBytes = AsInt(_registry.GetValue(keyPath, "EstimatedSize")) is { } kb and > 0 ? kb * 1024L : null,
        };
    }

    public async Task<SoftwareOperationResult> UninstallAsync(InstalledApp app, Action<string>? onOutputLine = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        SoftwareOperationResult result;
        if (app.Kind == InstalledAppKind.StoreApp && !string.IsNullOrEmpty(app.PackageName))
        {
            result = await RemoveStorePackageAsync(app.PackageName, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            result = await UninstallProgramAsync(app, onOutputLine, cancellationToken).ConfigureAwait(false);
        }

        Invalidate();
        return result;
    }

    private async Task<SoftwareOperationResult> UninstallProgramAsync(InstalledApp app, Action<string>? onOutputLine, CancellationToken cancellationToken)
    {
        // 1. Chocolatey-installed packages go back through Chocolatey so its records stay consistent.
        if (app.InstalledByChocolatey && !string.IsNullOrEmpty(app.ChocoId))
        {
            var chocoResult = await _choco.UninstallPackageAsync(app.ChocoId, app.Name, onOutputLine, cancellationToken).ConfigureAwait(false);
            if (chocoResult.Success)
            {
                return chocoResult;
            }

            _log.Warning($"Chocolatey uninstall of '{app.ChocoId}' failed: {chocoResult.Message}");
        }

        // 2. A curated external app with a WinGet id is uninstalled through WinGet. Windows-tab entries (Edge, WebView2,
        //    OneDrive, ...) carry WinGet ids for reinstalling only: WinGet either does not know the runtime id or cannot
        //    remove a per-user package from this elevated session (0x8A15007D), so those programs use their own
        //    registered uninstaller below (the dedicated cleanup scripts live on the Windows apps tab).
        var definition = app.CatalogId is null ? null : _catalog.Find(app.CatalogId);
        var isWindowsEntry = definition is not null && definition.Tab == SoftwareTab.WindowsApps;
        if (!isWindowsEntry && definition?.PreferredWinGetId is { } winGetId)
        {
            var source = definition.MsStoreId == winGetId ? "msstore" : "winget";
            var winGetResult = await _winGet.UninstallAsync(winGetId, source, InstallScope.Default, onOutputLine, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (winGetResult.Success)
            {
                return winGetResult;
            }

            _log.Info($"WinGet uninstall of '{winGetId}' did not succeed ({winGetResult.Message}); trying the registered uninstaller.");
        }

        // 3. The program's own registered uninstall command, parsed and hardened in Core.
        var command = InstallCommandLine.ParseUninstallString(app.UninstallString);
        if (command is null)
        {
            return isWindowsEntry
                ? SoftwareOperationResult.Fail($"{app.Name} is a Windows component without a usable uninstall command here. Remove it from the Windows apps tab so AkariOS's cleanup script runs.")
                : SoftwareOperationResult.Fail($"AkariOS cannot safely run the uninstall command registered for {app.Name}. Remove it from Windows Settings instead.");
        }

        // msiexec is registered without a path; resolve it to the system copy. Anything else must already be absolute.
        var fileName = command.FileName;
        if (!Path.IsPathRooted(fileName) && command.Kind == UninstallCommandKind.Msi)
        {
            fileName = Path.Combine(_systemRoot, "System32", "msiexec.exe");
        }

        if (!Path.IsPathRooted(fileName))
        {
            return SoftwareOperationResult.Fail($"The uninstall command registered for {app.Name} is not an absolute path, so AkariOS will not run it.");
        }

        var run = await _runner.RunAsync(fileName, command.Arguments, onOutputLine, onOutputLine, cancellationToken).ConfigureAwait(false);
        return run.ExitCode is 0 or 3010
            ? SoftwareOperationResult.Ok()
            : SoftwareOperationResult.Fail($"{app.Name} uninstaller exited with code {run.ExitCode}.");
    }

    private async Task<SoftwareOperationResult> RemoveStorePackageAsync(string packageName, CancellationToken cancellationToken)
    {
        var quoted = RemovalScriptBuilder.PsQuote(packageName);
        var sid = string.IsNullOrWhiteSpace(_interactiveSid) ? "" : " -User " + RemovalScriptBuilder.PsQuote(_interactiveSid);
        var script = $"$packages = @(Get-AppxPackage -Name {quoted}{sid} -ErrorAction Stop); if ($packages.Count -eq 0) {{ throw 'The package is not installed.' }}; $packages | ForEach-Object {{ Remove-AppxPackage -Package $_.PackageFullName{sid} -ErrorAction Stop }}";
        var arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + script))}";
        var result = await _runner.RunAsync(_powershellPath, arguments, null, null, cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0
            ? SoftwareOperationResult.Ok()
            : SoftwareOperationResult.Fail(WinGetOutputParser.ExtractDiagnosticLine(result.StandardError) ?? "The Store package could not be removed.");
    }

    public async Task<SoftwareOperationResult> UpdateAsync(InstalledApp app, IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        var result = app.UpdateVia switch
        {
            UpdateVia.WinGet when !string.IsNullOrEmpty(app.WinGetId) => await _winGet.UpgradeAsync(app.WinGetId, "winget", progress, cancellationToken).ConfigureAwait(false),
            UpdateVia.Store when !string.IsNullOrEmpty(app.MsStoreId ?? app.WinGetId) => await _winGet.UpgradeAsync(app.MsStoreId ?? app.WinGetId!, "msstore", progress, cancellationToken).ConfigureAwait(false),
            UpdateVia.Chocolatey when !string.IsNullOrEmpty(app.ChocoId) => await _choco.UpgradePackageAsync(app.ChocoId, app.Name, progress, cancellationToken).ConfigureAwait(false),
            _ => SoftwareOperationResult.Fail($"No update source is known for {app.Name}."),
        };

        Invalidate();
        return result;
    }

    private static string? AsString(object? value)
        => value switch
        {
            null => null,
            string text => text,
            string[] multi => multi.FirstOrDefault(),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };

    private static int? AsInt(object? value)
    {
        try
        {
            return value switch
            {
                null => null,
                int number => number,
                long number => unchecked((int)number),
                string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => Convert.ToInt32(value, CultureInfo.InvariantCulture),
            };
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }

    private static DateTime? ParseInstallDate(string? value)
        => !string.IsNullOrWhiteSpace(value) && DateTime.TryParseExact(value.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
}
