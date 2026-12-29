using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>Lazy special-handler registry: handlers are resolved on first lookup so the graph cannot re-enter construction.</summary>
public sealed class SpecialSettingHandlerRegistry : ISpecialSettingHandlerRegistry
{
    private readonly Lazy<IReadOnlyDictionary<string, ISpecialSettingHandler>> _handlers;

    public SpecialSettingHandlerRegistry(Func<IReadOnlyDictionary<string, ISpecialSettingHandler>> handlersFactory)
    {
        ArgumentNullException.ThrowIfNull(handlersFactory);
        _handlers = new Lazy<IReadOnlyDictionary<string, ISpecialSettingHandler>>(() =>
        {
            var source = handlersFactory() ?? throw new InvalidOperationException("The special-handler factory returned null.");
            var copy = new Dictionary<string, ISpecialSettingHandler>(StringComparer.OrdinalIgnoreCase);
            foreach (var (settingId, handler) in source)
            {
                copy[settingId] = handler;
            }

            return copy;
        }, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public static SpecialSettingHandlerRegistry Empty { get; } = new(() => new Dictionary<string, ISpecialSettingHandler>());

    public ISpecialSettingHandler? TryGet(string settingId) => _handlers.Value.GetValueOrDefault(settingId);
}

/// <summary>File operations used by the Windows Update policy handler, scoped to the system directory.</summary>
public interface IUpdateFileSystem
{
    string System32Directory { get; }

    bool FileExists(string path);

    void MoveFile(string source, string destination);

    void DeleteFile(string path);
}

/// <summary>
/// Special handler for the Windows Update policy mode ("updates-policy-mode"). The mode is not one registry
/// state: Active/Paused/Disabled differ in service start types, scheduled-task states, critical update DLL
/// renames and an update-cache cleanup, with the catalog's registry block applied afterwards. Paused and
/// Disabled first apply the feature's recommended settings so dependent settings match the chosen mode.
/// </summary>
public sealed class UpdatesPolicyModeHandler : ISpecialSettingHandler
{
    public const string SettingId = "updates-policy-mode";
    public const int PausedIndex = 2;
    public const int DisabledIndex = 3;

    private static readonly string[] UpdateServices = ["wuauserv", "UsoSvc", "WaaSMedicSvc"];

    private static readonly (string Service, string StartType)[] EnabledServiceStartTypes =
    [
        ("wuauserv", "auto"),
        ("UsoSvc", "auto"),
        ("WaaSMedicSvc", "demand"),
    ];

    private static readonly string[] CriticalDlls = ["WaaSMedicSvc.dll", "wuaueng.dll"];

    private static readonly string[] DisableTaskFolders =
    [
        @"\Microsoft\Windows\InstallService\",
        @"\Microsoft\Windows\UpdateOrchestrator\",
        @"\Microsoft\Windows\UpdateAssistant\",
        @"\Microsoft\Windows\WaaSMedic\",
        @"\Microsoft\Windows\WindowsUpdate\",
    ];

    private static readonly string[] EnableTaskFolders =
    [
        @"\Microsoft\Windows\UpdateOrchestrator\",
        @"\Microsoft\Windows\WindowsUpdate\",
    ];

    private readonly IAkariLogService _log;
    private readonly IProcessLauncher _processes;
    private readonly IPowerShellRunner _powerShell;
    private readonly IStateWriter _stateWriter;
    private readonly IAsyncEffectRunner _asyncEffects;
    private readonly ICatalogSettingsRegistry _registry;
    private readonly IUpdateFileSystem _files;

    public UpdatesPolicyModeHandler(
        IAkariLogService log,
        IProcessLauncher processes,
        IPowerShellRunner powerShell,
        IStateWriter stateWriter,
        IAsyncEffectRunner asyncEffects,
        ICatalogSettingsRegistry registry,
        IUpdateFileSystem files)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _processes = processes ?? throw new ArgumentNullException(nameof(processes));
        _powerShell = powerShell ?? throw new ArgumentNullException(nameof(powerShell));
        _stateWriter = stateWriter ?? throw new ArgumentNullException(nameof(stateWriter));
        _asyncEffects = asyncEffects ?? throw new ArgumentNullException(nameof(asyncEffects));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public async Task<bool> TryApplySpecialSettingAsync(
        string settingId,
        object? value,
        ISettingApplicationService? settingApplicationService = null)
    {
        if (!string.Equals(settingId, SettingId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (value is not int index)
        {
            return false;
        }

        await ApplyUpdatesPolicyModeAsync(index, settingApplicationService).ConfigureAwait(false);
        return true;
    }

    public async Task ApplyUpdatesPolicyModeAsync(int selectionIndex, ISettingApplicationService? settingApplicationService = null)
    {
        _log.Info($"Applying updates policy mode with index {selectionIndex}.");

        switch (selectionIndex)
        {
            case 0:
            case 1:
            case 4:
                await ApplyActiveModeAsync(selectionIndex).ConfigureAwait(false);
                break;
            case PausedIndex:
                await ApplyPausedModeAsync(settingApplicationService).ConfigureAwait(false);
                break;
            case DisabledIndex:
                await ApplyDisabledModeAsync(settingApplicationService).ConfigureAwait(false);
                break;
            default:
                throw new ArgumentException($"Invalid selection index: {selectionIndex}.", nameof(selectionIndex));
        }

        _log.Info($"Successfully applied updates policy mode index {selectionIndex}.");
    }

    private async Task ApplyActiveModeAsync(int index)
    {
        await RestoreCriticalDllsAsync().ConfigureAwait(false);
        await EnableUpdateServicesAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(EnableTaskFolders, enable: true).ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(index).ConfigureAwait(false);
    }

    private async Task ApplyPausedModeAsync(ISettingApplicationService? settingApplicationService)
    {
        await ApplyRecommendedBestEffortAsync(settingApplicationService, "pausing updates").ConfigureAwait(false);
        await RestoreCriticalDllsAsync().ConfigureAwait(false);
        await SetUpdateServicesManualAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(EnableTaskFolders, enable: true).ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(PausedIndex).ConfigureAwait(false);
    }

    private async Task ApplyDisabledModeAsync(ISettingApplicationService? settingApplicationService)
    {
        await ApplyRecommendedBestEffortAsync(settingApplicationService, "disabling updates").ConfigureAwait(false);
        await DisableUpdateServicesAsync().ConfigureAwait(false);
        await SetUpdateTasksEnabledAsync(DisableTaskFolders, enable: false).ConfigureAwait(false);
        await RenameCriticalDllsAsync().ConfigureAwait(false);
        await CleanupUpdateFilesAsync().ConfigureAwait(false);
        await ApplyRegistrySettingsForIndexAsync(DisabledIndex).ConfigureAwait(false);
    }

    private async Task ApplyRecommendedBestEffortAsync(ISettingApplicationService? settingApplicationService, string phase)
    {
        _log.Info($"Applying recommended settings before {phase}.");
        try
        {
            if (settingApplicationService is null)
            {
                throw new InvalidOperationException("A setting application service is required to apply recommended settings.");
            }

            await settingApplicationService.ApplyRecommendedSettingsForFeatureAsync(SettingId).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to apply some recommended settings: {ex.Message}");
        }
    }

    private async Task RunCommandAsync(string command)
    {
        try
        {
            await _processes.RunAsync("cmd.exe", $"/c chcp 65001 && {command}", null, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Command-line helpers are best effort; the registry state and live read-back report the outcome.
        }
    }

    private async Task TakeOwnershipAndGrantAsync(string path)
    {
        await RunCommandAsync($"takeown /f \"{path}\"").ConfigureAwait(false);
        await RunCommandAsync($"icacls \"{path}\" /grant *S-1-1-0:F").ConfigureAwait(false);
    }

    private async Task DisableUpdateServicesAsync()
    {
        foreach (var service in UpdateServices)
        {
            await RunCommandAsync($"net stop {service}").ConfigureAwait(false);
            await RunCommandAsync($"sc config {service} start= disabled").ConfigureAwait(false);
            await RunCommandAsync($"sc failure {service} reset= 0 actions= \"\"").ConfigureAwait(false);
            _log.Info($"Disabled service: {service}.");
        }
    }

    private async Task EnableUpdateServicesAsync()
    {
        foreach (var (service, startType) in EnabledServiceStartTypes)
        {
            await RunCommandAsync($"sc config {service} start= {startType}").ConfigureAwait(false);
            await RunCommandAsync($"net start {service}").ConfigureAwait(false);
            _log.Info($"Enabled service: {service}.");
        }
    }

    private async Task SetUpdateServicesManualAsync()
    {
        foreach (var service in UpdateServices)
        {
            await RunCommandAsync($"sc config {service} start= demand").ConfigureAwait(false);
            _log.Info($"Set {service} to manual.");
        }
    }

    private async Task SetUpdateTasksEnabledAsync(string[] folderPaths, bool enable)
    {
        var cmdlet = enable ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
        foreach (var folderPath in folderPaths)
        {
            try
            {
                var script = $"Get-ScheduledTask -TaskPath '{folderPath}' -ErrorAction SilentlyContinue | {cmdlet} -ErrorAction SilentlyContinue";
                await _powerShell.RunScriptAsync(script).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to process update tasks in {folderPath}: {ex.Message}");
            }
        }
    }

    private (string DllPath, string BackupPath) GetDllPaths(string dll)
    {
        var directory = _files.System32Directory.TrimEnd('\\', '/');
        return (
            $@"{directory}\{dll}",
            $@"{directory}\{Path.GetFileNameWithoutExtension(dll)}_BAK.dll");
    }

    private async Task RenameCriticalDllsAsync()
    {
        foreach (var dll in CriticalDlls)
        {
            try
            {
                var (dllPath, backupPath) = GetDllPaths(dll);
                if (_files.FileExists(backupPath))
                {
                    if (!_files.FileExists(dllPath))
                    {
                        continue;
                    }

                    _log.Info($"Conflict detected for {dll}; deleting the stale backup.");
                    await TakeOwnershipAndGrantAsync(backupPath).ConfigureAwait(false);
                    _files.DeleteFile(backupPath);
                }

                if (!_files.FileExists(dllPath) || _files.FileExists(backupPath))
                {
                    continue;
                }

                await TakeOwnershipAndGrantAsync(dllPath).ConfigureAwait(false);
                _files.MoveFile(dllPath, backupPath);
                _log.Info($"Renamed {dll} to its backup.");
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to rename {dll}: {ex.Message}");
            }
        }
    }

    private async Task RestoreCriticalDllsAsync()
    {
        foreach (var dll in CriticalDlls)
        {
            try
            {
                var (dllPath, backupPath) = GetDllPaths(dll);
                if (!_files.FileExists(backupPath))
                {
                    continue;
                }

                await TakeOwnershipAndGrantAsync(backupPath).ConfigureAwait(false);
                if (_files.FileExists(dllPath))
                {
                    _log.Info($"Windows already restored {dll}; removing the backup.");
                    _files.DeleteFile(backupPath);
                }
                else
                {
                    _files.MoveFile(backupPath, dllPath);
                    _log.Info($"Restored {dll} from its backup.");
                }
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to restore {dll}: {ex.Message}");
            }
        }
    }

    private async Task CleanupUpdateFilesAsync()
    {
        try
        {
            const string script = "Remove-Item 'C:\\Windows\\SoftwareDistribution\\*' -Recurse -Force -ErrorAction SilentlyContinue";
            await _powerShell.RunScriptAsync(script).ConfigureAwait(false);
            _log.Info("Cleaned the SoftwareDistribution folder.");
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to clean update files: {ex.Message}");
        }
    }

    private async Task ApplyRegistrySettingsForIndexAsync(int index)
    {
        // The setting's States are authored one-per-option in option order; States[index] is the chosen mode.
        var setting = _registry.GetById(SettingId);
        if (setting is null || index < 0 || index >= setting.States.Count)
        {
            _log.Warning($"'{SettingId}' is missing from the catalog or option {index} is out of range; registry block skipped.");
            return;
        }

        var plan = ApplyPlan.From(ApplyPlanBuilder.Build(setting, setting.States[index].Label));
        var result = ApplyExecutor.Execute(plan, _stateWriter);
        var failures = result.Failures.Concat(await _asyncEffects.RunAllAsync(plan.AsyncEffects).ConfigureAwait(false)).ToList();
        if (failures.Count > 0)
        {
            _log.Warning($"{failures.Count}/{plan.Total} update-policy apply operation(s) failed: {string.Join("; ", failures)}");
        }
    }
}
