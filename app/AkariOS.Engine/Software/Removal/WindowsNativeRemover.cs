using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Software;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>Queues a file or empty folder for deletion at the next restart (MoveFileEx with MOVEFILE_DELAY_UNTIL_REBOOT).</summary>
internal static class RebootDelete
{
    private const int MoveFileDelayUntilReboot = 0x4;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "MoveFileExW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MoveFileExW(string existingFileName, string? newFileName, int flags);

    public static void Schedule(string path)
    {
        LiveSystemGuard.ThrowIfUnderTest("schedule a path for deletion on the next restart");
        if (!MoveFileExW(path, null, MoveFileDelayUntilReboot))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }
}

/// <summary>Folder roots the native removers work against (defaults come from the current environment; tests use temp folders).</summary>
public sealed record SoftwareFolders(
    string SystemRoot,
    string ProgramFiles,
    string ProgramFilesX86,
    string LocalAppData,
    string ProgramData,
    string CommonDesktop,
    string CommonStartMenu,
    string UserDesktop,
    string UserPrograms)
{
    public static SoftwareFolders Current(string? systemRoot = null)
        => new(
            systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs));
}

/// <summary>
/// Native removal steps (D-028, AkariOS-style): typed C# instead of generated PowerShell scripts and scheduled tasks.
/// Store packages go through <see cref="IPackageManager"/> (WinRT PackageManager), capabilities and optional features
/// through the DISM cmdlets, OneNote through its registered uninstaller, and Edge / EdgeUpdate / WebView2 / OneDrive
/// run their vendor uninstallers and clean up folders, shortcuts, services, tasks and registry keys. Reinstall
/// prevention (EdgeUpdate policies, AllowUninstall) replaces "keep removed" scripts as the primary mechanism.
/// </summary>
public sealed class WindowsNativeRemover : IWindowsAppRemover
{
    public const string EdgePackageName = "Microsoft.MicrosoftEdge.Stable";
    public const string EdgeUninstallGuid = "{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}";
    public const string WebView2UninstallGuid = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

    public const string MachineUninstall = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    public const string MachineUninstall32 = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    public const string UserUninstall = @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public const string EdgeUpdateDevKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdateDev";
    public const string EdgeUpdatePolicyKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\EdgeUpdate";

    private static readonly string[] EdgeProcesses = ["MicrosoftEdgeUpdate", "msedge", "Resume", "CrossDeviceResume"];
    private static readonly string[] EdgeFullProcesses = ["MicrosoftEdgeUpdate", "msedge", "Resume", "CrossDeviceResume", "msedgewebview2", "WidgetService", "Widgets", "WidgetBoard"];

    private readonly IPackageManager _packages;
    private readonly IRegistryAccess _registry;
    private readonly IStreamingProcessRunner _runner;
    private readonly IProcessController _processes;
    private readonly IAkariLogService _log;
    private readonly Action<string> _scheduleDeleteOnReboot;

    public WindowsNativeRemover(
        IPackageManager packages,
        IRegistryAccess registry,
        IStreamingProcessRunner runner,
        IProcessController processes,
        SoftwareFolders folders,
        IAkariLogService log,
        Action<string>? scheduleDeleteOnReboot = null)
    {
        _packages = packages;
        _registry = registry;
        _runner = runner;
        _processes = processes;
        Folders = folders;
        _log = log;
        _scheduleDeleteOnReboot = scheduleDeleteOnReboot ?? RebootDelete.Schedule;
    }

    public SoftwareFolders Folders { get; }

    private string PowerShellPath => Path.Combine(Folders.SystemRoot, @"System32\WindowsPowerShell\v1.0\powershell.exe");

    private string SystemTool(string name) => Path.Combine(Folders.SystemRoot, "System32", name);

    // ---- Standard entries ---------------------------------------------------------------------------------

    public async Task<IReadOnlyList<SoftwareItemFailure>> RemoveStandardAsync(
        IReadOnlyList<SoftwareItem> items,
        AppxInventorySnapshot snapshot,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var failures = new List<SoftwareItemFailure>();
        var inventory = await _packages.ReadAsync(null, cancellationToken).ConfigureAwait(false);
        var removedPackageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new SoftwareProgress(item.Id, "Removing…"));
            var problems = new List<string>();

            switch (item.Kind)
            {
                case SoftwareKind.Capability:
                    var prefix = item.CapabilityName ?? "";
                    var capabilities = snapshot.InstalledCapabilities
                        .Where(name => name.Equals(prefix, StringComparison.OrdinalIgnoreCase) || name.StartsWith(prefix + "~", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    foreach (var capability in capabilities)
                    {
                        var exit = await RunPowerShellAsync($"Remove-WindowsCapability -Online -Name {RemovalScriptBuilder.PsQuote(capability)} -ErrorAction Stop | Out-Null", cancellationToken).ConfigureAwait(false);
                        if (exit != 0)
                        {
                            problems.Add($"DISM could not remove capability {capability} (exit {exit}).");
                        }
                    }

                    break;

                case SoftwareKind.OptionalFeature:
                    var feature = item.OptionalFeatureName ?? "";
                    if (snapshot.OptionalFeatureStates.TryGetValue(feature, out var state) && state.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        var exit = await RunPowerShellAsync($"Disable-WindowsOptionalFeature -Online -FeatureName {RemovalScriptBuilder.PsQuote(feature)} -NoRestart -ErrorAction Stop | Out-Null", cancellationToken).ConfigureAwait(false);
                        if (exit != 0)
                        {
                            problems.Add($"DISM could not disable feature {feature} (exit {exit}).");
                        }
                    }

                    break;

                default:
                    foreach (var name in item.AppxPackageNames)
                    {
                        // Deprovision first so Windows does not register the app again for new accounts.
                        foreach (var provisioned in inventory.Provisioned.Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList())
                        {
                            var error = await _packages.DeprovisionAsync(provisioned, cancellationToken).ConfigureAwait(false);
                            if (error is not null)
                            {
                                _log.Warning($"Provisioned copy of {provisioned.Name} stayed: {error}");
                            }
                        }

                        foreach (var package in inventory.Installed.Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList())
                        {
                            var error = await _packages.RemoveForAllUsersAsync(package, cancellationToken).ConfigureAwait(false);
                            if (error is not null)
                            {
                                problems.Add($"Could not remove package {package.FullName}: {error}");
                            }
                        }

                        removedPackageNames.Add(name);
                    }

                    if (item.AppxPackageNames.Any(RemovalScriptMarkers.IsOneNotePackage))
                    {
                        await RemoveOneNoteAsync(problems, cancellationToken).ConfigureAwait(false);
                    }

                    break;
            }

            if (problems.Count > 0)
            {
                failures.Add(new SoftwareItemFailure(item.Id, string.Join(" ", problems)));
            }
        }

        // Removing any Game Bar package: point the Game Bar protocols at a no-op handler so the Store stops prompting.
        if (removedPackageNames.Any(RemovalScriptMarkers.IsGameBarPackage))
        {
            ApplyGameBarRedirect();
        }

        return failures;
    }

    private void ApplyGameBarRedirect()
    {
        var systray = "\"" + Path.Combine(Folders.SystemRoot, @"System32\systray.exe") + "\"";
        foreach (var protocol in new[] { "ms-gamebar", "ms-gamebarservices" })
        {
            try
            {
                var key = @"HKEY_CLASSES_ROOT\" + protocol;
                _registry.EnsureKey(key);
                _registry.SetValue(key, "", "URL:" + protocol, RegistryValueType.String);
                _registry.SetValue(key, "URL Protocol", "", RegistryValueType.String);
                _registry.SetValue(key, "NoOpenWith", "", RegistryValueType.String);
                var commandKey = key + @"\shell\open\command";
                _registry.EnsureKey(commandKey);
                _registry.SetValue(commandKey, "", systray, RegistryValueType.String);
            }
            catch (Exception ex)
            {
                _log.Warning($"Could not redirect {protocol}: {ex.Message}");
            }
        }
    }

    private async Task RemoveOneNoteAsync(List<string> problems, CancellationToken cancellationToken)
    {
        _processes.StopProcesses(["OneNote", "ONENOTE", "ONENOTEM"]);
        var ran = false;
        foreach (var root in new[] { MachineUninstall, UserUninstall })
        {
            foreach (var keyName in _registry.GetSubKeyNames(root))
            {
                if (!keyName.StartsWith("OneNote", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var key = root + "\\" + keyName;
                if (_registry.GetValue(key, "UninstallString") is not string command || string.IsNullOrWhiteSpace(command))
                {
                    continue;
                }

                var extra = command.Contains("OfficeClickToRun.exe", StringComparison.OrdinalIgnoreCase) ? "DisplayLevel=False" : "/silent";
                var (exe, args) = InstallCommandLine.SplitCommand(command);
                if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
                {
                    continue;
                }

                ran = true;
                await RunAsync(exe, (args + " " + extra).Trim(), cancellationToken).ConfigureAwait(false);
            }
        }

        if (!ran)
        {
            _log.Info("OneNote: no registered uninstaller was found; only the AppX package is removed.");
        }
    }

    // ---- Edge / EdgeUpdate / WebView2 ---------------------------------------------------------------------

    public async Task<SoftwareOperationResult> RemoveEdgeAsync(
        bool removeWebView2,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report(new SoftwareProgress("windows-app-edge", "Stopping Edge…"));

        // Edge's uninstaller refuses to run unless uninstalling is allowed by this value.
        _registry.SetValue(EdgeUpdateDevKey, "AllowUninstall", 1, RegistryValueType.DWord);
        await StopEdgeAsync(removeWebView2, cancellationToken).ConfigureAwait(false);

        // The setup uninstaller also requires the (usually absent) legacy Edge stub folder.
        var legacyFolder = Path.Combine(Folders.SystemRoot, @"SystemApps\Microsoft.MicrosoftEdge_8wekyb3d8bbwe");
        var createdLegacy = false;
        try
        {
            if (!Directory.Exists(legacyFolder))
            {
                Directory.CreateDirectory(legacyFolder);
                await File.WriteAllBytesAsync(Path.Combine(legacyFolder, "MicrosoftEdge.exe"), [], cancellationToken).ConfigureAwait(false);
                createdLegacy = true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warning($"Could not create the legacy Edge stub: {ex.Message}");
        }

        // Run every registered "Microsoft Edge" uninstaller (normal setup.exe or the Enterprise MSI).
        progress?.Report(new SoftwareProgress("windows-app-edge", "Running the Edge uninstaller…"));
        var uninstallersRun = 0;
        var exitCodes = new List<int>();
        foreach (var root in new[] { MachineUninstall32, MachineUninstall, UserUninstall })
        {
            foreach (var keyName in _registry.GetSubKeyNames(root))
            {
                var key = root + "\\" + keyName;
                if (!string.Equals(_registry.GetValue(key, "DisplayName") as string, "Microsoft Edge", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (_registry.GetValue(key, "UninstallString") is not string command || string.IsNullOrWhiteSpace(command))
                {
                    continue;
                }

                uninstallersRun++;
                exitCodes.Add(await RunEdgeUninstallerAsync(command, cancellationToken).ConfigureAwait(false));
            }
        }

        if (uninstallersRun == 0)
        {
            foreach (var setup in FindEdgeSetups())
            {
                uninstallersRun++;
                exitCodes.Add(await RunAsync(setup, "--uninstall --system-level --verbose-logging --force-uninstall --silent", cancellationToken).ConfigureAwait(false));
            }
        }

        // Clear any leftover AppX registration + provisioned copy of Edge.
        try
        {
            var inventory = await _packages.ReadAsync(null, cancellationToken).ConfigureAwait(false);
            foreach (var package in inventory.Installed.Where(entry => entry.Name.Equals(EdgePackageName, StringComparison.OrdinalIgnoreCase)))
            {
                await _packages.RemoveForAllUsersAsync(package, cancellationToken).ConfigureAwait(false);
            }

            foreach (var provisioned in inventory.Provisioned.Where(entry => entry.Name.Equals(EdgePackageName, StringComparison.OrdinalIgnoreCase)))
            {
                await _packages.DeprovisionAsync(provisioned, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"Edge package cleanup failed: {ex.Message}");
        }

        if (createdLegacy)
        {
            TryDeleteDirectory(legacyFolder);
        }

        progress?.Report(new SoftwareProgress("windows-app-edge", "Cleaning up Edge leftovers…"));
        foreach (var folder in EdgeFolders())
        {
            TryDeleteDirectory(folder);
        }

        DeleteShortcuts("*Edge*.lnk");
        foreach (var key in new[]
                 {
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Edge",
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Edge",
                     @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Edge",
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\Clients\StartMenuInternet\Microsoft Edge",
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Clients\StartMenuInternet\Microsoft Edge",
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
                     MachineUninstall + @"\Microsoft Edge",
                     MachineUninstall32 + @"\Microsoft Edge",
                 })
        {
            TryDeleteKey(key);
        }

        await DeleteServiceAsync("MicrosoftEdgeElevationService", cancellationToken).ConfigureAwait(false);

        // Keep Edge Update from reinstalling Edge while it still updates WebView2 (which stays unless removeWebView2).
        _registry.SetValue(EdgeUpdatePolicyKey, "Install" + EdgeUninstallGuid, 0, RegistryValueType.DWord);
        _registry.SetValue(EdgeUpdatePolicyKey, "DoNotUpdateToEdgeWithChromium", 1, RegistryValueType.DWord);

        if (removeWebView2)
        {
            await RemoveWebView2AndEdgeUpdateAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            try
            {
                var ifeo = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\ie_to_edge_stub.exe";
                _registry.EnsureKey(ifeo);
                _registry.SetValue(ifeo, "Debugger", "\"" + SystemTool("cmd.exe") + "\" /c exit 0", RegistryValueType.String);
            }
            catch (Exception ex)
            {
                _log.Warning($"Could not set the legacy link redirect: {ex.Message}");
            }
        }

        var message = $"Edge uninstallers run: {uninstallersRun}; exit codes: {(exitCodes.Count > 0 ? string.Join(",", exitCodes) : "none")}";
        _log.Info("Edge removal finished. " + message);
        return SoftwareOperationResult.Ok(message);
    }

    private async Task RemoveWebView2AndEdgeUpdateAsync(CancellationToken cancellationToken)
    {
        _processes.StopProcesses(["MicrosoftEdgeUpdate", "msedgewebview2", "SearchHost", "WidgetService", "Widgets", "WidgetBoard"]);

        // Each EdgeUpdate version unregisters itself before the folder goes.
        var edgeUpdateRoot = Path.Combine(Folders.ProgramFilesX86, @"Microsoft\EdgeUpdate");
        if (Directory.Exists(edgeUpdateRoot))
        {
            foreach (var versionFolder in SafeDirectories(edgeUpdateRoot).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var updateExe = Path.Combine(versionFolder, "MicrosoftEdgeUpdate.exe");
                if (!File.Exists(updateExe))
                {
                    continue;
                }

                await RunAsync(updateExe, "/unregsvc", cancellationToken).ConfigureAwait(false);
                await RunAsync(updateExe, "/uninstall", cancellationToken).ConfigureAwait(false);
            }
        }

        foreach (var service in new[] { "edgeupdate", "edgeupdatem" })
        {
            await DeleteServiceAsync(service, cancellationToken).ConfigureAwait(false);
        }

        await UnregisterTasksAsync("*EdgeUpdate*", cancellationToken).ConfigureAwait(false);
        _registry.SetValue(EdgeUpdatePolicyKey, "Install" + WebView2UninstallGuid, 0, RegistryValueType.DWord);

        foreach (var folder in new[]
                 {
                     edgeUpdateRoot,
                     Path.Combine(Folders.ProgramFilesX86, @"Microsoft\EdgeWebView"),
                     Path.Combine(Folders.ProgramFilesX86, @"Microsoft\EdgeCore"),
                     Path.Combine(Folders.ProgramData, @"Microsoft\EdgeUpdate"),
                 })
        {
            TryDeleteDirectory(folder);
        }

        foreach (var key in new[]
                 {
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate",
                     @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\EdgeUpdate",
                     @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\EdgeUpdate",
                     MachineUninstall32 + @"\Microsoft EdgeWebView",
                     MachineUninstall + @"\Microsoft EdgeWebView",
                 })
        {
            TryDeleteKey(key);
        }
    }

    private async Task StopEdgeAsync(bool includeWebView2, CancellationToken cancellationToken)
    {
        foreach (var service in new[] { "edgeupdate", "edgeupdatem" })
        {
            await RunAsync(SystemTool("sc.exe"), $"stop {service}", cancellationToken).ConfigureAwait(false);
        }

        _processes.StopProcesses(includeWebView2 ? EdgeFullProcesses : EdgeProcesses);
    }

    private IEnumerable<string> EdgeFolders()
    {
        yield return Path.Combine(Folders.ProgramFilesX86, @"Microsoft\Edge");
        yield return Path.Combine(Folders.ProgramFiles, @"Microsoft\Edge");
        yield return Path.Combine(Folders.LocalAppData, @"Microsoft\Edge");
    }

    private IEnumerable<string> FindEdgeSetups()
    {
        foreach (var baseFolder in new[] { Folders.ProgramFilesX86, Folders.ProgramFiles, Folders.LocalAppData })
        {
            var appRoot = Path.Combine(baseFolder, @"Microsoft\Edge\Application");
            foreach (var versionFolder in SafeDirectories(appRoot))
            {
                var setup = Path.Combine(versionFolder, @"Installer\setup.exe");
                if (File.Exists(setup))
                {
                    yield return setup;
                }
            }
        }
    }

    private async Task<int> RunEdgeUninstallerAsync(string commandLine, CancellationToken cancellationToken)
    {
        if (commandLine.Contains("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match(commandLine, @"\{[0-9A-Fa-f\-]{36}\}");
            return match.Success
                ? await RunAsync(SystemTool("msiexec.exe"), $"/x {match.Value} /qn /norestart", cancellationToken).ConfigureAwait(false)
                : -1;
        }

        var (exe, args) = InstallCommandLine.SplitCommand(commandLine);
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
        {
            return -1;
        }

        if (string.IsNullOrWhiteSpace(args))
        {
            args = "--uninstall --system-level --verbose-logging";
        }

        if (!args.Contains("--force-uninstall", StringComparison.OrdinalIgnoreCase))
        {
            args += " --force-uninstall";
        }

        if (!args.Contains("--silent", StringComparison.OrdinalIgnoreCase))
        {
            args += " --silent";
        }

        return await RunAsync(exe, args.Trim(), cancellationToken).ConfigureAwait(false);
    }

    // ---- OneDrive -----------------------------------------------------------------------------------------

    public async Task<SoftwareOperationResult> RemoveOneDriveAsync(
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report(new SoftwareProgress("windows-app-onedrive", "Stopping OneDrive…"));
        _processes.StopProcesses(["OneDrive", "OneDriveSetup", "FileCoAuth", "FileSyncHelper"]);

        progress?.Report(new SoftwareProgress("windows-app-onedrive", "Running the OneDrive uninstaller…"));
        var uninstallersRun = 0;
        var exitCodes = new List<int>();

        // The built-in client's setup uses "-uninstall".
        foreach (var setup in new[] { Path.Combine(Folders.SystemRoot, @"System32\OneDriveSetup.exe"), Path.Combine(Folders.SystemRoot, @"SysWOW64\OneDriveSetup.exe") })
        {
            if (File.Exists(setup))
            {
                uninstallersRun++;
                exitCodes.Add(await RunAsync(setup, "-uninstall", cancellationToken).ConfigureAwait(false));
            }
        }

        // The Microsoft 365 / per-machine copy uses "/uninstall /allusers".
        var folders = new[]
        {
            Path.Combine(Folders.ProgramFiles, "Microsoft OneDrive"),
            Path.Combine(Folders.ProgramFilesX86, "Microsoft OneDrive"),
            Path.Combine(Folders.LocalAppData, @"Microsoft\OneDrive"),
        };
        foreach (var folder in folders.Where(Directory.Exists))
        {
            foreach (var setup in SafeFiles(folder, "OneDriveSetup.exe"))
            {
                uninstallersRun++;
                exitCodes.Add(await RunAsync(setup, "/uninstall /allusers", cancellationToken).ConfigureAwait(false));
            }
        }

        foreach (var folder in folders)
        {
            // Explorer keeps its FileSyncShell DLL loaded from the user's folder, so a plain delete can fail and
            // leaves the client behind half-removed. Anything that cannot go now is queued for deletion at restart.
            TryDeleteDirectory(folder, logFailure: false);
            if (Directory.Exists(folder))
            {
                ScheduleLockedLeftovers(folder);
            }
        }

        await UnregisterTasksAsync("*OneDrive*", cancellationToken).ConfigureAwait(false);
        DeleteShortcuts("*OneDrive*.lnk");

        foreach (var key in new[]
                 {
                     @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\OneDrive",
                     @"HKEY_CURRENT_USER\SOFTWARE\Classes\CLSID\{018D5C66-4533-4307-9B53-224DE2ED1FE6}",
                     @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{018D5C66-4533-4307-9B53-224DE2ED1FE6}",
                 })
        {
            TryDeleteKey(key);
        }

        try
        {
            var inventory = await _packages.ReadAsync(null, cancellationToken).ConfigureAwait(false);
            foreach (var name in new[] { "Microsoft.OneDriveSync", "Microsoft.OneDrive.Photos" })
            {
                foreach (var package in inventory.Installed.Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    await _packages.RemoveForAllUsersAsync(package, cancellationToken).ConfigureAwait(false);
                }

                foreach (var provisioned in inventory.Provisioned.Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    await _packages.DeprovisionAsync(provisioned, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"OneDrive package cleanup failed: {ex.Message}");
        }

        var message = $"OneDrive uninstallers run: {uninstallersRun}; exit codes: {(exitCodes.Count > 0 ? string.Join(",", exitCodes) : "none")}";
        _log.Info("OneDrive removal finished. " + message);
        return SoftwareOperationResult.Ok(message);
    }

    // ---- Shared helpers ------------------------------------------------------------------------------------

    private async Task<int> RunPowerShellAsync(string script, CancellationToken cancellationToken)
    {
        var arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand "
                        + Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + script));
        return await RunAsync(PowerShellPath, arguments, cancellationToken).ConfigureAwait(false);
    }

    private async Task UnregisterTasksAsync(string namePattern, CancellationToken cancellationToken)
    {
        var script = $"Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object {{ $_.TaskName -like {RemovalScriptBuilder.PsQuote(namePattern)} }} | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue";
        await RunPowerShellAsync(script, cancellationToken).ConfigureAwait(false);
    }

    private async Task DeleteServiceAsync(string serviceName, CancellationToken cancellationToken)
    {
        await RunAsync(SystemTool("sc.exe"), $"stop {serviceName}", cancellationToken).ConfigureAwait(false);
        await RunAsync(SystemTool("sc.exe"), $"delete {serviceName}", cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _runner.RunAsync(fileName, arguments, null, null, cancellationToken).ConfigureAwait(false);
            return result.ExitCode;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warning($"Could not run '{Path.GetFileName(fileName)} {arguments}': {ex.Message}");
            return -1;
        }
    }

    private void DeleteShortcuts(string pattern)
    {
        foreach (var root in new[] { Folders.UserDesktop, Folders.CommonDesktop, Folders.UserPrograms, Folders.CommonStartMenu }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
                {
                    TryDeleteFile(file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Shortcut cleanup is best effort.
            }
        }
    }

    private void TryDeleteKey(string keyPath)
    {
        try
        {
            _registry.DeleteKey(keyPath);
        }
        catch (Exception ex)
        {
            _log.Warning($"Could not delete registry key {keyPath}: {ex.Message}");
        }
    }

    private void TryDeleteDirectory(string path, bool logFailure = true)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (logFailure)
            {
                _log.Warning($"Could not delete folder {path}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Queues the files and folders that could not be deleted yet (for example because Explorer has a shell extension
    /// DLL loaded) for deletion at the next restart: files first, then folders deepest-first, since a folder can only
    /// go once it is empty. Returns the number of paths scheduled.
    /// </summary>
    public int ScheduleLockedLeftovers(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return 0;
        }

        var scheduled = 0;
        var files = SafeFiles(folder, "*");
        foreach (var file in files)
        {
            if (TrySchedule(file))
            {
                scheduled++;
            }
        }

        // Remove what is already empty now, then queue the remaining folders deepest-first.
        foreach (var directory in SafeDirectories(folder).OrderByDescending(path => path.Length))
        {
            try
            {
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Still locked; queued below.
            }
        }

        foreach (var directory in SafeDirectories(folder).OrderByDescending(path => path.Length))
        {
            if (Directory.Exists(directory) && TrySchedule(directory))
            {
                scheduled++;
            }
        }

        if (Directory.Exists(folder))
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
                else if (TrySchedule(folder))
                {
                    scheduled++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warning($"Could not queue {folder} for deletion: {ex.Message}");
            }
        }

        _log.Info($"OneDrive cleanup: {scheduled} leftover item(s) under {folder} are queued for deletion at the next restart (a file was in use).");
        return scheduled;
    }

    private bool TrySchedule(string path)
    {
        try
        {
            _scheduleDeleteOnReboot(path);
            return true;
        }
        catch (Exception ex)
        {
            _log.Warning($"Could not schedule {path} for deletion at restart: {ex.Message}");
            return false;
        }
    }

    private void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort.
        }
    }

    private static IEnumerable<string> SafeDirectories(string root)
    {
        try
        {
            return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static IEnumerable<string> SafeFiles(string root, string pattern)
    {
        try
        {
            return Directory.Exists(root) ? Directory.GetFiles(root, pattern, SearchOption.AllDirectories) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
