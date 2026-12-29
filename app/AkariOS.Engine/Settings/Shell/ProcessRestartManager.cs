using System.Diagnostics;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Turns declared restart and notification behavior into action: coalesced broadcasts on the thread pool,
/// Num Lock sync, process/service restarts (suppressible for bulk applies) and pending-Explorer registration.
/// Explorer is deliberately never restarted here; it is only registered so the user restarts the shell once.
/// </summary>
public sealed class ProcessRestartManager : IProcessRestartManager
{
    private const int SlowBroadcastMs = 500;

    private readonly IWindowsUiService _ui;
    private readonly IConfigImportState _importState;
    private readonly IPendingRestartService _pending;
    private readonly IDesktopRefresher _desktop;
    private readonly IServiceControlBackend _services;
    private readonly IAkariLogService _log;
    private readonly AsyncLocal<BroadcastBatch?> _batch = new();
    private int _suppressCount;

    public ProcessRestartManager(
        IWindowsUiService ui,
        IConfigImportState importState,
        IPendingRestartService pending,
        IDesktopRefresher desktop,
        IServiceControlBackend services,
        IAkariLogService log)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _importState = importState ?? throw new ArgumentNullException(nameof(importState));
        _pending = pending ?? throw new ArgumentNullException(nameof(pending));
        _desktop = desktop ?? throw new ArgumentNullException(nameof(desktop));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <summary>Test seam: the most recent fire-and-forget broadcast task.</summary>
    public Task LastBroadcastTask { get; private set; } = Task.CompletedTask;

    public IDisposable SuppressRestarts()
    {
        Interlocked.Increment(ref _suppressCount);
        return new SuppressScope(this);
    }

    public IDisposable CoalesceBroadcasts()
    {
        var batch = new BroadcastBatch(this, _batch.Value);
        _batch.Value = batch;
        return batch;
    }

    public Task HandleProcessAndServiceRestartsAsync(Setting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        var (processes, services) = CollectRestartTargets([setting]);

        if (setting.Apply.NotifyWindows.HasFlag(WindowsChange.NumLock))
        {
            _ui.MatchNumLockToSavedValue();
        }

        return HandleRestartsAsync(
            processes.FirstOrDefault(),
            services.FirstOrDefault(),
            setting.Id,
            setting.Apply.NotifyWindows & ~WindowsChange.NumLock);
    }

    public Task FlushCoalescedRestartsAsync(IEnumerable<Setting> appliedSettings)
    {
        if (appliedSettings is null)
        {
            return Task.CompletedTask;
        }

        var settings = appliedSettings.Where(setting => setting is not null).ToList();
        var (processes, services) = CollectRestartTargets(settings);

        // Explorer is never restarted by a bulk apply either: register every carrying setting and send one
        // broadcast for the whole batch instead.
        if (processes.Remove(RestartProcess.ExplorerName))
        {
            var notices = WindowsChange.Settings;
            foreach (var setting in settings)
            {
                notices |= setting.Apply.NotifyWindows & (WindowsChange.Appearance | WindowsChange.Desktop);
            }

            LogBroadcastDispatch(notices, settingId: null);
            RunBroadcast(notices, settingId: null);

            foreach (var setting in settings.Where(setting => RestartTarget.IsExplorer(setting.Apply.Restart)))
            {
                _pending.Register(setting.Id);
            }
        }

        FlushSets(processes, services);
        return Task.CompletedTask;
    }

    public static (HashSet<string> Processes, HashSet<string> Services) CollectRestartTargets(IEnumerable<Setting> settings)
    {
        var processes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var services = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in settings)
        {
            switch (setting.Apply.Restart)
            {
                case RestartProcess process when !string.IsNullOrEmpty(process.Name):
                    processes.Add(process.Name);
                    break;
                case RestartService service when !string.IsNullOrEmpty(service.Name):
                    services.Add(service.Name);
                    break;
            }
        }

        return (processes, services);
    }

    private Task HandleRestartsAsync(string? restartProcess, string? restartService, string settingId, WindowsChange notices)
    {
        var isExplorer = RestartProcess.NamesExplorer(restartProcess);

        // Two independent reasons to notify Windows: a setting that can change appearance or the desktop also
        // gets the generic shell refresh, and an Explorer-restart setting gets it so live-capable values apply now.
        if (isExplorer || (notices & (WindowsChange.Appearance | WindowsChange.Desktop)) != 0)
        {
            notices |= WindowsChange.Settings;
        }

        if (notices != WindowsChange.None)
        {
            if (_batch.Value is { } batch)
            {
                batch.Add(notices, [settingId]);
            }
            else
            {
                DispatchBroadcast(notices, settingId);
            }
        }

        // Only a restart-carrying setting raises the pending bar; a notice-only setting has already applied.
        if (isExplorer)
        {
            _pending.Register(settingId);
            return Task.CompletedTask;
        }

        if (Volatile.Read(ref _suppressCount) > 0)
        {
            LogSkippedRestart("restarts suppressed", restartProcess, restartService);
            return Task.CompletedTask;
        }

        if (_importState.IsActive)
        {
            LogSkippedRestart("config import mode", restartProcess, restartService);
            return Task.CompletedTask;
        }

        if (!string.IsNullOrEmpty(restartProcess))
        {
            RestartProcessByName(restartProcess, settingId);
        }

        if (!string.IsNullOrEmpty(restartService))
        {
            RestartServiceByName(restartService, settingId);
        }

        return Task.CompletedTask;
    }

    private void DispatchBroadcast(WindowsChange notices, string? settingId)
    {
        LogBroadcastDispatch(notices, settingId);
        LastBroadcastTask = Task.Run(() => RunBroadcast(notices, settingId));
    }

    private void LogBroadcastDispatch(WindowsChange notices, string? settingId)
        => _log.Info($"Broadcasting shell refresh ({BroadcastVariant(notices)}) for {BroadcastScope(settingId)}.");

    private static string BroadcastVariant(WindowsChange notices)
        => ((notices.HasFlag(WindowsChange.Appearance) ? "theme+" : string.Empty)
            + (notices.HasFlag(WindowsChange.Desktop) ? "desktop+" : string.Empty)
            + (notices.HasFlag(WindowsChange.Accessibility) ? "accessibility+" : string.Empty)
            + (notices.HasFlag(WindowsChange.Settings) ? "generic" : string.Empty)).TrimEnd('+');

    private static string BroadcastScope(string? settingId)
        => string.IsNullOrEmpty(settingId) ? "(coalesced)" : $"'{settingId}'";

    private void RunBroadcast(WindowsChange notices, string? settingId)
    {
        var variant = BroadcastVariant(notices);
        var scope = BroadcastScope(settingId);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (notices.HasFlag(WindowsChange.Appearance))
            {
                _ui.BroadcastThemeRefresh();
            }

            if (notices.HasFlag(WindowsChange.Accessibility))
            {
                _ui.BroadcastAccessibilitySettingChange();
            }

            if (notices.HasFlag(WindowsChange.Settings))
            {
                _ui.BroadcastShellRefresh();
            }

            // Last, so a shell refresh cannot undo the desktop refresh.
            if (notices.HasFlag(WindowsChange.Desktop))
            {
                _desktop.RefreshDesktop();
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _log.Error($"Shell broadcast ({variant}) {scope} failed after {stopwatch.ElapsedMilliseconds}ms.", ex);
            return;
        }

        stopwatch.Stop();
        var elapsed = stopwatch.ElapsedMilliseconds;
        if (elapsed >= SlowBroadcastMs)
        {
            _log.Warning($"Shell broadcast ({variant}) {scope} took {elapsed}ms; other top-level windows are slow to process it.");
        }
        else
        {
            _log.Info($"Shell broadcast ({variant}) {scope} took {elapsed}ms.");
        }
    }

    private void FlushSets(HashSet<string> processes, HashSet<string> services)
    {
        if (processes.Count == 0 && services.Count == 0)
        {
            return;
        }

        _log.Info($"Flushing coalesced restarts: {processes.Count} process(es), {services.Count} service(s).");
        foreach (var process in processes)
        {
            RestartProcessByName(process, settingIdForLog: null);
        }

        foreach (var service in services)
        {
            RestartServiceByName(service, settingIdForLog: null);
        }
    }

    // Explorer never reaches here; both entry points intercept it and register it as pending instead.
    private void RestartProcessByName(string processName, string? settingIdForLog)
    {
        if (RestartProcess.IsRegional(processName))
        {
            _log.Info(settingIdForLog is not null
                ? $"Broadcasting the regional settings change for '{settingIdForLog}'."
                : "Broadcasting the regional settings change (coalesced).");
            _ui.BroadcastRegionalSettingChange();
            return;
        }

        _log.Info(settingIdForLog is not null
            ? $"Restarting process '{processName}' for '{settingIdForLog}'."
            : $"Restarting process '{processName}' (coalesced).");
        try
        {
            _ui.KillProcess(processName);
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to restart process '{processName}': {ex.Message}");
        }
    }

    private void RestartServiceByName(string serviceName, string? settingIdForLog)
    {
        _log.Info(settingIdForLog is not null
            ? $"Restarting service '{serviceName}' for '{settingIdForLog}'."
            : $"Restarting service '{serviceName}' (coalesced).");
        try
        {
            if (serviceName.Contains('*'))
            {
                var fragment = serviceName.Replace("*", string.Empty);
                var matching = _services.ServiceNames()
                    .Where(name => name.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var name in matching)
                {
                    try
                    {
                        _services.RestartIfRunning(name);
                    }
                    catch (Exception ex)
                    {
                        _log.Warning($"Failed to restart service '{name}': {ex.Message}");
                    }
                }
            }
            else
            {
                _services.RestartIfRunning(serviceName);
            }
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to restart service '{serviceName}': {ex.Message}");
        }
    }

    private void LogSkippedRestart(string reason, string? restartProcess, string? restartService)
    {
        if (!string.IsNullOrEmpty(restartProcess))
        {
            _log.Info($"Skipping process restart for '{restartProcess}' ({reason}; a parent will restart).");
        }

        if (!string.IsNullOrEmpty(restartService))
        {
            _log.Info($"Skipping service restart for '{restartService}' ({reason}; a parent will restart).");
        }
    }

    private sealed class SuppressScope : IDisposable
    {
        private ProcessRestartManager? _owner;

        public SuppressScope(ProcessRestartManager owner) => _owner = owner;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            if (owner is not null)
            {
                Interlocked.Decrement(ref owner._suppressCount);
            }
        }
    }

    // Nested scopes hand their notices to the outer one, so only the outermost scope broadcasts.
    private sealed class BroadcastBatch : IDisposable
    {
        private readonly ProcessRestartManager _owner;
        private readonly BroadcastBatch? _previous;
        private readonly List<string> _settingIds = [];
        private WindowsChange _notices;
        private int _disposed;

        public BroadcastBatch(ProcessRestartManager owner, BroadcastBatch? previous)
        {
            _owner = owner;
            _previous = previous;
        }

        public void Add(WindowsChange notices, IEnumerable<string> settingIds)
        {
            lock (_settingIds)
            {
                _notices |= notices;
                _settingIds.AddRange(settingIds);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            _owner._batch.Value = _previous;
            lock (_settingIds)
            {
                if (_settingIds.Count == 0)
                {
                    return;
                }

                if (_previous is not null)
                {
                    _previous.Add(_notices, _settingIds);
                }
                else
                {
                    _owner.DispatchBroadcast(_notices, string.Join("', '", _settingIds));
                }
            }
        }
    }
}
