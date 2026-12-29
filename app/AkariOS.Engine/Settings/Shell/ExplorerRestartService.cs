using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Restarts the Windows shell on explicit user action. Single-flight, always off the caller's thread, graceful
/// exit first and terminate as fallback, relaunch through the captured interactive-user token, and clears the
/// pending-restart state only on success.
/// </summary>
public sealed class ExplorerRestartService : IExplorerRestartService
{
    private const string ExplorerProcessName = "explorer";
    private const string ExplorerExecutable = "explorer.exe";

    // winlogon's AutoRestartShell only covers an unexpected stop, so it is waited for only on the terminate
    // branch (4 x 500ms); the manual launch may take longer to produce a visible shell (20 x 500ms).
    private const int AutoRestartAttempts = 4;
    private const int ManualRestartAttempts = 20;
    private const int PollDelayMs = 500;
    private const int KillTimeoutMs = 5000;
    private const int GracefulExitTimeoutMs = 3000;

    private readonly IWindowsUiService _ui;
    private readonly IInteractiveProcessLauncher _launcher;
    private readonly IPendingRestartService _pending;
    private readonly IAkariLogService _log;
    private readonly Func<int, Task> _delay;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ExplorerRestartService(
        IWindowsUiService ui,
        IInteractiveProcessLauncher launcher,
        IPendingRestartService pending,
        IAkariLogService log,
        Func<int, Task>? delay = null)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _pending = pending ?? throw new ArgumentNullException(nameof(pending));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _delay = delay ?? (milliseconds => Task.Delay(milliseconds));
    }

    public void BroadcastShellRefresh() => _ui.BroadcastShellRefresh();

    public void BroadcastThemeRefresh() => _ui.BroadcastThemeRefresh();

    public async Task<OperationOutcome> RestartAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Task.Run because the semaphore is normally uncontended: without it the whole restart would run
            // inline on the UI thread and the pending bar's progress would never render.
            return await Task.Run(RestartCoreAsync, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<OperationOutcome> RestartCoreAsync()
    {
        // Captured before anything is stopped: once the shell is dead there is nothing left to harvest.
        IShellRelaunchToken? relaunchToken = null;
        try
        {
            // Generic refresh only: the relaunched shell reads the theme from the registry and gets the full
            // broadcast after it is back.
            _ui.BroadcastShellRefresh();

            var terminated = false;
            if (_ui.IsProcessRunning(ExplorerProcessName))
            {
                relaunchToken = _launcher.CaptureShellToken();
                _log.Info("Stopping Explorer.");

                // Ask first: a graceful exit lets Explorer save the desktop layout and folder views.
                if (_ui.TryGracefulShellExit(GracefulExitTimeoutMs))
                {
                    _log.Info("Explorer exited gracefully.");
                }
                else
                {
                    terminated = true;
                    _log.Info("Explorer did not exit gracefully in time; terminating it.");
                    if (!_ui.KillProcessAndWait(ExplorerProcessName, KillTimeoutMs))
                    {
                        _log.Warning("Explorer did not confirm exit within the timeout; continuing.");
                    }
                }
            }
            else
            {
                _log.Info("Explorer was not running; starting it.");
            }

            var backOnItsOwn = terminated && await WaitForShellReadyAsync(AutoRestartAttempts).ConfigureAwait(false);

            if (!backOnItsOwn)
            {
                // Look for a live shell window before spawning: a second Explorer over a working shell opens a
                // stray folder window. The probe fails closed, so an unreadable answer still relaunches.
                if (_ui.IsShellWindowAlive())
                {
                    _log.Info("A shell is already back; not launching a second Explorer.");
                    if (!_ui.IsShellReady()
                        && !await WaitForShellReadyAsync(ManualRestartAttempts).ConfigureAwait(false))
                    {
                        _log.Warning("Shell window is alive, but taskbar bands did not finish initializing within the timeout; continuing.");
                    }
                }
                else
                {
                    _log.Info("Relaunching Explorer.");
                    TryRelaunch(relaunchToken);

                    var ready = await WaitForShellReadyAsync(ManualRestartAttempts).ConfigureAwait(false);
                    if (!ready && !_ui.IsShellWindowAlive())
                    {
                        _log.Error("Explorer did not come back after a manual launch.");
                        return OperationOutcome.Failed("Explorer did not come back after a manual launch.");
                    }

                    if (!ready)
                    {
                        _log.Warning("Shell window is alive, but taskbar bands did not finish initializing within the timeout; continuing.");
                    }
                }
            }

            // A fresh shell gets the full picture, theme included; already off the UI thread.
            _ui.BroadcastThemeRefresh();
            _ui.BroadcastShellRefresh();

            // Cleared on success only, so a failed restart keeps the bar up for a retry.
            _pending.Clear();
            _log.Info("Explorer restarted.");
            return OperationOutcome.Succeeded("Explorer restarted.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to restart Explorer: {ex.Message}", ex);
            return OperationOutcome.Failed(ex.Message);
        }
        finally
        {
            relaunchToken?.Dispose();
        }
    }

    private void TryRelaunch(IShellRelaunchToken? relaunchToken)
    {
        if (relaunchToken is null)
        {
            _log.Warning("No shell token was captured; falling back to the interactive-user launch.");
        }
        else if (relaunchToken.TryLaunch(ExplorerExecutable))
        {
            return;
        }
        else
        {
            _log.Warning("The captured shell token failed to launch Explorer; falling back to the interactive-user launch.");
        }

        _launcher.LaunchPartiallyElevatedFallback(ExplorerExecutable);
    }

    // Delay first: this runs right after the shell was stopped, and checking before the delay reads a dying
    // process as "already back".
    private async Task<bool> WaitForShellReadyAsync(int attempts)
    {
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            await _delay(PollDelayMs).ConfigureAwait(false);
            if (_ui.IsShellReady())
            {
                return true;
            }
        }

        return false;
    }
}
