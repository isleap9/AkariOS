using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Management;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;
using AkariOS.Core.Startup;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Foundation.Engine.Management;

public sealed class WindowsStartupAppsService : IStartupAppsService
{
    private readonly IRegistryAccess _registry;
    private readonly IUserSession _session;
    private readonly IAkariLogService _log;

    public WindowsStartupAppsService(IRegistryAccess registry, IUserSession session, IAkariLogService log)
    {
        _registry = registry;
        _session = session;
        _log = log;
        LiveSystemGuard.ThrowIfUnderTest("manage startup apps");
    }

    public Task<StartupScanResult> ScanAsync(CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            try
            {
                var entries = new List<StartupEntry>();
                ReadRunKey(entries, "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Run",
                    "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run",
                    "Current user", "Registry (current user)");
                ReadRunKey(entries, "HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\Run",
                    "HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run",
                    "All users", "Registry (all users)");

                var userFolder = Path.Combine(_session.ProfileDirectory, "AppData", "Roaming", "Microsoft", "Windows", "Start Menu", "Programs", "Startup");
                ReadFolder(entries, userFolder, "Current user", "Startup folder (current user)");
                var commonFolder = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
                if (!string.IsNullOrWhiteSpace(commonFolder))
                {
                    ReadFolder(entries, commonFolder, "All users", "Startup folder (all users)");
                }

                return new StartupScanResult(entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList());
            }
            catch (Exception ex)
            {
                _log.Error("Scanning startup apps failed.", ex);
                return new StartupScanResult([], ex.Message);
            }
        }, cancellationToken);

    private void ReadRunKey(List<StartupEntry> entries, string runKey, string approvalKey, string scope, string location)
    {
        foreach (var name in _registry.GetValueNames(runKey))
        {
            if (_registry.GetValue(runKey, name) is not string command || string.IsNullOrWhiteSpace(command))
            {
                continue;
            }

            var enabled = true;
            if (_registry.GetValue(approvalKey, name) is byte[] approval && approval.Length > 0)
            {
                enabled = (approval[0] & 1) == 0;
            }

            entries.Add(new StartupEntry(
                $"run|{scope}|{name}",
                name,
                command,
                PublisherOf(command),
                location,
                scope,
                enabled,
                CanRemove: true,
                CanToggle: true));
        }
    }

    private void ReadFolder(List<StartupEntry> entries, string folder, string scope, string location)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            var filename = Path.GetFileName(file);
            entries.Add(new StartupEntry(
                $"folder|{scope}|{filename}",
                Path.GetFileNameWithoutExtension(file),
                file,
                string.Empty,
                location,
                scope,
                IsEnabled: true,
                CanRemove: true,
                CanToggle: false));
        }
    }

    private static string PublisherOf(string command)
    {
        try
        {
            var path = command.Trim();
            if (path.StartsWith('"'))
            {
                var end = path.IndexOf('"', 1);
                path = end > 1 ? path[1..end] : path.Trim('"');
            }
            else
            {
                var space = path.IndexOf(' ');
                if (space > 0 && !File.Exists(path))
                {
                    path = path[..space];
                }
            }

            return File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).CompanyName ?? string.Empty : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public Task<OperationOutcome> SetEnabledAsync(StartupEntry entry, bool enabled, CancellationToken cancellationToken = default)
        => Task.Run(() => SetEnabledCore(entry, enabled), cancellationToken);

    private OperationOutcome SetEnabledCore(StartupEntry entry, bool enabled)
    {
        if (!entry.CanToggle)
        {
            return OperationOutcome.Failed("This startup folder item can only be removed.");
        }

        var parts = entry.Id.Split('|', 3);
        if (parts.Length != 3 || parts[0] != "run")
        {
            return OperationOutcome.Failed("Unknown startup entry.");
        }

        var scope = parts[1];
        var name = parts[2];
        var approvalKey = scope == "Current user"
            ? "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run"
            : "HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";
        var data = new byte[12];
        data[0] = enabled ? (byte)0x02 : (byte)0x03;
        var ok = _registry.SetValue(approvalKey, name, data, RegistryValueType.Binary);
        if (ok && _registry.GetValue(approvalKey, name) is byte[] read && read.Length > 0 && ((read[0] & 1) == 0) == enabled)
        {
            _log.Info($"{(enabled ? "Enabled" : "Disabled")} startup app '{name}'.");
            return OperationOutcome.Succeeded();
        }

        return OperationOutcome.Failed($"Could not {(enabled ? "enable" : "disable")} '{entry.Name}'.");
    }

    public Task<OperationOutcome> RemoveAsync(StartupEntry entry, CancellationToken cancellationToken = default)
        => Task.Run(() => RemoveCore(entry), cancellationToken);

    private OperationOutcome RemoveCore(StartupEntry entry)
    {
        var parts = entry.Id.Split('|', 3);
        if (parts.Length != 3)
        {
            return OperationOutcome.Failed("Unknown startup entry.");
        }

        if (parts[0] == "run")
        {
            var runKey = parts[1] == "Current user"
                ? "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Run"
                : "HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\Run";
            var ok = _registry.DeleteValue(runKey, parts[2]) && _registry.GetValue(runKey, parts[2]) is null;
            if (ok)
            {
                _log.Info($"Removed startup app '{entry.Name}'.");
                return OperationOutcome.Succeeded();
            }

            return OperationOutcome.Failed($"Could not remove startup app '{entry.Name}'.");
        }

        if (parts[0] == "folder")
        {
            var folder = parts[1] == "Current user"
                ? Path.Combine(_session.ProfileDirectory, "AppData", "Roaming", "Microsoft", "Windows", "Start Menu", "Programs", "Startup")
                : Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
            var path = Path.Combine(folder, parts[2]);
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                if (!File.Exists(path))
                {
                    _log.Info($"Removed startup item '{entry.Name}'.");
                    return OperationOutcome.Succeeded();
                }
            }
            catch (Exception ex)
            {
                return OperationOutcome.Failed(ex.Message);
            }
        }

        return OperationOutcome.Failed($"Could not remove startup item '{entry.Name}'.");
    }
}

public sealed class WindowsServiceManagementService : IServiceManagementService
{
    private static readonly HashSet<string> CriticalServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "RpcSs", "DcomLaunch", "PlugPlay", "Power", "EventLog", "Schedule", "BFE", "MpsSvc",
        "WinDefend", "Dhcp", "Dnscache", "LanmanWorkstation", "ProfSvc", "UserManager", "CryptSvc",
    };

    private static readonly HashSet<string> SuggestedServices = new(CriticalServices, StringComparer.OrdinalIgnoreCase)
    {
        "SysMain", "WSearch", "DiagTrack", "dmwappushservice", "MapsBroker", "lfsvc", "PcaSvc",
        "Spooler", "Fax", "RemoteRegistry", "TermService", "TabletInputService", "TrkWks",
        "WMPNetworkSvc", "XblAuthManager", "XblGameSave", "XboxGipSvc", "XboxNetApiSvc",
        "XboxOneSvc", "RetailDemo", "WalletService", "storsvc", "CDPUserSvc", "OneSyncSvc",
        "DusmSvc", "WpnService", "WpnUserService", "Dosvc", "WerSvc", "seclogon", "SCardSvr",
        "PrintNotify", "bthserv", "BDESVC", "WbioSrvc", "WlanSvc", "wuauserv", "BITS", "UsoSvc",
        "WaaSMedicSvc",
    };

    private readonly IServiceControlBackend _backend;
    private readonly IRegistryAccess _registry;
    private readonly IAkariLogService _log;

    public WindowsServiceManagementService(IServiceControlBackend backend, IRegistryAccess registry, IAkariLogService log)
    {
        _backend = backend;
        _registry = registry;
        _log = log;
        LiveSystemGuard.ThrowIfUnderTest("manage Windows services");
    }

    private static string ResolveLocalized(string? text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        if (!text.StartsWith('@'))
        {
            return text;
        }

        try
        {
            var buffer = new StringBuilder(2048);
            var hr = SHLoadIndirectString(text, buffer, buffer.Capacity, IntPtr.Zero);
            return hr == 0 && buffer.Length > 0 ? buffer.ToString() : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

    public Task<ServiceScanResult> ScanAsync(CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            try
            {
                var list = new List<ServiceEntry>();
                foreach (var name in _backend.ServiceNames())
                {
                    var key = $@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\{name}";
                    var display = ResolveLocalized(_registry.GetValue(key, "DisplayName") as string, name);
                    var description = ResolveLocalized(_registry.GetValue(key, "Description") as string, string.Empty);
                    var startRaw = _registry.GetValue(key, "Start");
                    var start = startRaw is null ? 3 : Convert.ToInt32(startRaw);
                    var enumStart = Enum.IsDefined(typeof(ServiceStartType), start) ? (ServiceStartType)start : ServiceStartType.Manual;
                    var state = _backend.GetState(name);
                    list.Add(new ServiceEntry(name, string.IsNullOrWhiteSpace(display) ? name : display, description, enumStart,
                        state == ServiceRunState.Running, CriticalServices.Contains(name), SuggestedServices.Contains(name)));
                }

                return new ServiceScanResult(list.OrderBy(s => s.DisplayName, StringComparer.OrdinalIgnoreCase).ToList());
            }
            catch (Exception ex)
            {
                _log.Error("Scanning services failed.", ex);
                return new ServiceScanResult([], ex.Message);
            }
        }, cancellationToken);

    public Task<OperationOutcome> SetStartTypeAsync(ServiceEntry service, ServiceStartType startType, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            var ok = _backend.ChangeStartType(service.Name, (int)startType);
            if (!ok)
            {
                return OperationOutcome.Failed($"The service manager rejected the new start type for {service.Name}.");
            }

            if (startType == ServiceStartType.Disabled)
            {
                try { _backend.Stop(service.Name); } catch { }
            }
            else if (startType == ServiceStartType.Automatic)
            {
                try
                {
                    if (_backend.GetState(service.Name) == ServiceRunState.Stopped) _backend.Start(service.Name);
                }
                catch { }
            }

            _log.Info($"Changed service {service.Name} start type to {startType}.");
            return OperationOutcome.Succeeded();
        }, cancellationToken);

    public Task<OperationOutcome> StartAsync(ServiceEntry service, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            try { _backend.Start(service.Name); return OperationOutcome.Succeeded(); }
            catch (Exception ex) { return OperationOutcome.Failed(ex.Message); }
        }, cancellationToken);

    public Task<OperationOutcome> StopAsync(ServiceEntry service, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            try { _backend.Stop(service.Name); return OperationOutcome.Succeeded(); }
            catch (Exception ex) { return OperationOutcome.Failed(ex.Message); }
        }, cancellationToken);
}

public sealed class WindowsScheduledTaskManagementService : IScheduledTaskManagementService
{
    private readonly IPowerShellRunner _powerShell;
    private readonly IScheduledTaskStateService _tasks;
    private readonly IAkariLogService _log;

    public WindowsScheduledTaskManagementService(IPowerShellRunner powerShell, IScheduledTaskStateService tasks, IAkariLogService log)
    {
        _powerShell = powerShell;
        _tasks = tasks;
        _log = log;
        LiveSystemGuard.ThrowIfUnderTest("manage scheduled tasks");
    }

    public async Task<ScheduledTaskScanResult> ScanAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var output = await _powerShell.RunScriptInMemoryAsync(
                "Get-ScheduledTask | ForEach-Object { [pscustomobject]@{ TaskPath = $_.TaskPath; TaskName = $_.TaskName; State = $_.State.ToString() } } | ConvertTo-Json -Depth 3 -Compress",
                cancellationToken);
            return new ScheduledTaskScanResult(ManagementJson.ParseTasks(output));
        }
        catch (Exception ex)
        {
            _log.Error("Scanning scheduled tasks failed.", ex);
            return new ScheduledTaskScanResult([], ex.Message);
        }
    }

    public Task<OperationOutcome> SetEnabledAsync(ScheduledTaskEntry task, bool enabled, CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            var ok = _tasks.SetTaskEnabled(task.Path, enabled);
            var current = _tasks.TaskEnabled(task.Path);
            return ok && current == enabled
                ? OperationOutcome.Succeeded()
                : OperationOutcome.Failed($"Could not {(enabled ? "enable" : "disable")} {task.Path}.");
        }, cancellationToken);
}

public sealed class WindowsFeaturesService : IWindowsFeaturesService
{
    private readonly IPowerShellRunner _powerShell;
    private readonly IAkariLogService _log;

    public WindowsFeaturesService(IPowerShellRunner powerShell, IAkariLogService log)
    {
        _powerShell = powerShell;
        _log = log;
        LiveSystemGuard.ThrowIfUnderTest("manage Windows optional features");
    }

    public async Task<WindowsFeatureScanResult> ScanAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var output = await _powerShell.RunScriptInMemoryAsync(
                "$f=Get-WindowsOptionalFeature -Online | ForEach-Object { [pscustomobject]@{ FeatureName=$_.FeatureName; State=$_.State.ToString(); RestartNeeded=$_.RestartNeeded } }; $c=Get-WindowsCapability -Online | ForEach-Object { [pscustomobject]@{ Name=$_.Name; State=$_.State.ToString() } }; [pscustomobject]@{Features=@($f);Capabilities=@($c)} | ConvertTo-Json -Depth 4 -Compress",
                cancellationToken);
            return new WindowsFeatureScanResult(ManagementJson.ParseFeatures(output));
        }
        catch (Exception ex)
        {
            _log.Error("Scanning Windows features failed.", ex);
            return new WindowsFeatureScanResult([], ex.Message);
        }
    }

    public async Task<OperationOutcome> SetEnabledAsync(WindowsFeatureEntry feature, bool enabled, CancellationToken cancellationToken = default)
    {
        var name = feature.Id.Replace("'", "''", StringComparison.Ordinal);
        string script;
        if (feature.Kind == WindowsFeatureKind.OptionalFeature)
        {
            script = enabled
                ? $"Enable-WindowsOptionalFeature -Online -FeatureName '{name}' -All -NoRestart | Out-Null"
                : $"Disable-WindowsOptionalFeature -Online -FeatureName '{name}' -NoRestart | Out-Null";
        }
        else
        {
            script = enabled
                ? $"Add-WindowsCapability -Online -Name '{name}' | Out-Null"
                : $"Remove-WindowsCapability -Online -Name '{name}' | Out-Null";
        }

        try
        {
            await _powerShell.RunScriptInMemoryAsync(script, cancellationToken);
            _log.Info($"{(enabled ? "Enabled" : "Disabled")} Windows feature {feature.Name}.");
            return OperationOutcome.Succeeded();
        }
        catch (Exception ex)
        {
            return OperationOutcome.Failed(ex.Message);
        }
    }
}
