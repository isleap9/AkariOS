using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Orchestrates Windows-tab operations (D-028): runs the native removers (<see cref="IWindowsAppRemover"/>), verifies
/// the outcome by re-reading the inventory, optionally keeps the legacy keep-removed scripts/tasks in sync when the
/// user opts in, and reinstalls through WinGet or DISM. All OS access goes through injected interfaces.
/// </summary>
public sealed class WindowsAppManager : IWindowsAppManager
{
    private readonly SoftwareCatalog _catalog;
    private readonly IAppxInventory _inventory;
    private readonly IWindowsAppRemover _remover;
    private readonly IStreamingProcessRunner _runner;
    private readonly KeepRemovedStore _store;
    private readonly IRemovalTaskRegistrar _tasks;
    private readonly IWinGetService _winGet;
    private readonly IAkariLogService _log;
    private readonly string _powershellPath;
    private readonly Func<string, bool> _pathExists;
    private readonly Func<string, bool> _directoryExists;
    private readonly string _programFilesX86;

    public WindowsAppManager(
        SoftwareCatalog catalog,
        IAppxInventory inventory,
        IWindowsAppRemover remover,
        IStreamingProcessRunner runner,
        KeepRemovedStore store,
        IRemovalTaskRegistrar tasks,
        IWinGetService winGet,
        IAkariLogService log,
        string? systemRoot = null,
        Func<string, bool>? pathExists = null,
        Func<string, bool>? directoryExists = null,
        string? programFilesX86 = null)
    {
        _catalog = catalog;
        _inventory = inventory;
        _remover = remover;
        _runner = runner;
        _store = store;
        _tasks = tasks;
        _winGet = winGet;
        _log = log;
        _powershellPath = Path.Combine(systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        _pathExists = pathExists ?? File.Exists;
        _directoryExists = directoryExists ?? Directory.Exists;
        _programFilesX86 = programFilesX86 ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    }

    public Task<AppxInventorySnapshot> ReadInventoryAsync(CancellationToken cancellationToken = default)
        => _inventory.ReadAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> GetKeptRemovedItemIdsAsync(CancellationToken cancellationToken = default)
        => _store.Load().AllItemIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task<SoftwareRemovalOutcome> RemoveAsync(
        IReadOnlyList<SoftwareItem> items,
        bool keepRemoved,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var plan = SoftwareRemovalPlanner.Plan(items);
        var failures = new List<SoftwareItemFailure>();
        var messages = new List<string>();

        foreach (var blocked in plan.Blocked)
        {
            failures.Add(new SoftwareItemFailure(blocked.Item.Id, blocked.Reason));
        }

        if (!plan.HasWork)
        {
            return new SoftwareRemovalOutcome([], failures, messages);
        }

        var accepted = plan.Accepted;
        foreach (var item in accepted)
        {
            progress?.Report(new SoftwareProgress(item.Id, "Removing…"));
        }

        // The capability / feature state the native remover needs comes from the inventory read before any change.
        var snapshotBefore = await _inventory.ReadAsync(cancellationToken).ConfigureAwait(false);

        // ---- Dedicated native flows: Edge (with optional WebView2 / EdgeUpdate) and OneDrive --------------------
        foreach (var group in accepted.Where(item => item.HasDedicatedScript).GroupBy(item => item.RemovalScriptId!, StringComparer.OrdinalIgnoreCase))
        {
            SoftwareOperationResult result;
            if (group.Key.Equals(RemovalScriptMarkers.EdgeScriptId, StringComparison.OrdinalIgnoreCase))
            {
                var removeWebView2 = group.Any(item => item.Id.Equals(RemovalScriptMarkers.EdgeWebViewItemId, StringComparison.OrdinalIgnoreCase));
                result = await _remover.RemoveEdgeAsync(removeWebView2, progress, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                result = await _remover.RemoveOneDriveAsync(progress, cancellationToken).ConfigureAwait(false);
            }

            if (!string.IsNullOrEmpty(result.Message))
            {
                messages.Add(result.Message);
            }

            if (!result.Success)
            {
                foreach (var item in group)
                {
                    failures.Add(new SoftwareItemFailure(item.Id, result.Message));
                }
            }
            else
            {
                _log.Info($"Native removal '{group.Key}': {result.Message}");
            }
        }

        // ---- Standard native removal: AppX packages, capabilities, optional features, OneNote, Game Bar redirect ----
        var standard = accepted.Where(item => !item.HasDedicatedScript).ToList();
        if (standard.Count > 0)
        {
            foreach (var failure in await _remover.RemoveStandardAsync(standard, snapshotBefore, progress, cancellationToken).ConfigureAwait(false))
            {
                failures.Add(failure);
            }
        }

        // ---- Optional keep-removed persistence (opt-in, default off): scripts + scheduled tasks -------------------
        if (keepRemoved)
        {
            var toKeep = accepted.Where(item => !failures.Any(failure => failure.ItemId == item.Id)).ToList();
            if (toKeep.Count > 0)
            {
                var state = _store.AddItems(_store.Load(), toKeep);
                await SyncAsync(state, cancellationToken).ConfigureAwait(false);
            }
        }

        // ---- Verify against a fresh inventory read ------------------------------------------------------------
        var snapshot = await _inventory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var removed = new List<string>();
        foreach (var item in accepted)
        {
            if (failures.Any(failure => failure.ItemId == item.Id))
            {
                continue;
            }

            var check = VerifyRemoved(item, snapshot);
            if (check.Removed)
            {
                removed.Add(item.Id);
                progress?.Report(new SoftwareProgress(item.Id, "Removed"));
            }
            else
            {
                failures.Add(new SoftwareItemFailure(item.Id, check.Message ?? "Still installed after removal."));
            }
        }

        if (accepted.Count > 0)
        {
            var summary = $"Software removal [{string.Join(", ", accepted.Select(item => item.Id))}]: removed {removed.Count}, failed {failures.Count}"
                          + (keepRemoved ? ", keep-removed on" : "");
            if (failures.Count > 0)
            {
                summary += "; failures: " + string.Join(" | ", failures.Select(failure => $"{failure.ItemId}: {failure.Message}"));
            }

            if (messages.Count > 0)
            {
                summary += "; messages: " + string.Join(" | ", messages.Take(5));
            }

            if (failures.Count > 0)
            {
                _log.Warning(summary);
            }
            else
            {
                _log.Info(summary);
            }
        }

        return new SoftwareRemovalOutcome(removed, failures, messages, Deferred: false);
    }

    public async Task<SoftwareOperationResult> ReinstallAsync(
        SoftwareItem item,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Kind == SoftwareKind.OptionalFeature && !string.IsNullOrEmpty(item.OptionalFeatureName))
        {
            var feature = AkariOS.Foundation.Engine.Software.RemovalScriptBuilder.PsQuote(item.OptionalFeatureName);
            var result = await RunPowerShellAsync(
                $"Enable-WindowsOptionalFeature -Online -FeatureName {feature} -NoRestart -All -ErrorAction Stop | Out-Null",
                cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                return SoftwareOperationResult.Fail($"Could not enable {item.Name}: {result.Message}");
            }

            await StopKeepingRemovedInternalAsync(item, cancellationToken).ConfigureAwait(false);
            return SoftwareOperationResult.Ok(item.RequiresReboot ? "Enabled. A restart is needed to finish." : "");
        }

        if (item.Kind == SoftwareKind.Capability && !string.IsNullOrEmpty(item.CapabilityName))
        {
            var capability = AkariOS.Foundation.Engine.Software.RemovalScriptBuilder.PsQuote(item.CapabilityName);
            var result = await RunPowerShellAsync(
                $"Add-WindowsCapability -Online -Name {capability} -ErrorAction Stop | Out-Null",
                cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                return SoftwareOperationResult.Fail($"Could not add {item.Name} back: {result.Message}");
            }

            await StopKeepingRemovedInternalAsync(item, cancellationToken).ConfigureAwait(false);
            return SoftwareOperationResult.Ok();
        }

        var useStoreSource = item.PreferredWinGetId is null && !string.IsNullOrEmpty(item.MsStoreId);
        if (item.PreferredWinGetId is null && !useStoreSource)
        {
            return SoftwareOperationResult.Fail($"{item.Name} has no reinstall route.");
        }

        var install = await _winGet.InstallAsync(item, useStoreSource, progress, cancellationToken).ConfigureAwait(false);
        if (!install.Success)
        {
            return install;
        }

        if (item.RemovalScriptId == RemovalScriptMarkers.EdgeScriptId)
        {
            await RunPowerShellAsync(
                "Remove-Item -Path 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options\\ie_to_edge_stub.exe' -Recurse -Force -ErrorAction SilentlyContinue",
                cancellationToken).ConfigureAwait(false);
        }

        await StopKeepingRemovedInternalAsync(item, cancellationToken).ConfigureAwait(false);
        return SoftwareOperationResult.Ok();
    }

    public async Task<SoftwareOperationResult> StopKeepingRemovedAsync(SoftwareItem item, CancellationToken cancellationToken = default)
    {
        await StopKeepingRemovedInternalAsync(item, cancellationToken).ConfigureAwait(false);
        return SoftwareOperationResult.Ok();
    }

    public async Task<SoftwareOperationResult> RepairKeepRemovedTasksAsync(CancellationToken cancellationToken = default)
    {
        var state = _store.Load();
        var ok = await SyncAsync(state, cancellationToken).ConfigureAwait(false);
        return ok ? SoftwareOperationResult.Ok() : SoftwareOperationResult.Fail("Some keep-removed tasks could not be registered.");
    }

    public static StandardRemovalPlan? BuildMergedStandardPlan(SoftwareCatalog catalog, IEnumerable<string> itemIds)
    {
        var items = new List<SoftwareItem>();
        foreach (var id in itemIds)
        {
            var item = catalog.Find(id);
            if (item is not null && !item.HasDedicatedScript)
            {
                items.Add(item);
            }
        }

        return SoftwareRemovalPlanner.Plan(items).Standard;
    }

    private async Task StopKeepingRemovedInternalAsync(SoftwareItem item, CancellationToken cancellationToken)
    {
        var state = _store.RemoveItems(_store.Load(), [item.Id]);
        await SyncAsync(state, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Regenerates the opt-in keep-removed scripts and scheduled tasks from the stored state; removes artifacts no longer needed.</summary>
    private async Task<bool> SyncAsync(KeepRemovedState state, CancellationToken cancellationToken)
    {
        var ok = true;

        var standard = BuildMergedStandardPlan(_catalog, state.StandardItems);
        if (standard is { IsEmpty: false })
        {
            var path = _store.PathFor(RemovalScriptBuilder.StandardScriptName);
            _store.WriteScript(RemovalScriptBuilder.StandardScriptName, RemovalScriptBuilder.BuildStandard(standard));
            ok &= await _tasks.RegisterAsync(new RemovalTaskSpec(RemovalScriptBuilder.StandardScriptName, path, RunAtStartup: false), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _store.DeleteScript(RemovalScriptBuilder.StandardScriptName);
            ok &= await _tasks.RemoveAsync(RemovalScriptBuilder.StandardScriptName, cancellationToken).ConfigureAwait(false);
        }

        if (state.EdgeItems.Count > 0)
        {
            var removeWebView2 = state.EdgeItems.Contains(RemovalScriptMarkers.EdgeWebViewItemId, StringComparer.OrdinalIgnoreCase);
            var path = _store.PathFor(RemovalScriptBuilder.EdgeScriptName);
            _store.WriteScript(RemovalScriptBuilder.EdgeScriptName, RemovalScriptBuilder.BuildEdge(removeWebView2));
            ok &= await _tasks.RegisterAsync(new RemovalTaskSpec(RemovalScriptBuilder.EdgeScriptName, path, RunAtStartup: true), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _store.DeleteScript(RemovalScriptBuilder.EdgeScriptName);
            ok &= await _tasks.RemoveAsync(RemovalScriptBuilder.EdgeScriptName, cancellationToken).ConfigureAwait(false);
        }

        if (state.OneDriveItems.Count > 0)
        {
            var path = _store.PathFor(RemovalScriptBuilder.OneDriveScriptName);
            _store.WriteScript(RemovalScriptBuilder.OneDriveScriptName, RemovalScriptBuilder.BuildOneDrive());
            ok &= await _tasks.RegisterAsync(new RemovalTaskSpec(RemovalScriptBuilder.OneDriveScriptName, path, RunAtStartup: false), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _store.DeleteScript(RemovalScriptBuilder.OneDriveScriptName);
            ok &= await _tasks.RemoveAsync(RemovalScriptBuilder.OneDriveScriptName, cancellationToken).ConfigureAwait(false);
        }

        return ok;
    }

    private (bool Removed, string? Message) VerifyRemoved(SoftwareItem item, AppxInventorySnapshot snapshot)
    {
        var filePresent = item.DetectionPaths.Any(path => SafePathExists(path));

        switch (item.Kind)
        {
            case SoftwareKind.Capability:
                var capabilityPrefix = item.CapabilityName ?? "";
                var capabilityPresent = snapshot.InstalledCapabilities.Any(name =>
                    name.Equals(capabilityPrefix, StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith(capabilityPrefix + "~", StringComparison.OrdinalIgnoreCase));
                return capabilityPresent
                    ? (false, $"{item.Name} is still installed.")
                    : (true, null);

            case SoftwareKind.OptionalFeature:
                return snapshot.OptionalFeatureStates.TryGetValue(item.OptionalFeatureName ?? "", out var featureState)
                       && featureState.Equals("Enabled", StringComparison.OrdinalIgnoreCase)
                    ? (false, $"{item.Name} is still enabled.")
                    : (true, null);

            case SoftwareKind.AppxPackage:
                var appxPresent = item.AppxPackageNames.Any(name => snapshot.InstalledPackages.Contains(name) || snapshot.ProvisionedPackages.Contains(name));
                // Some entries also leave a desktop program behind (Edge): it only counts as removed when its files are gone too.
                return appxPresent || filePresent ? (false, $"{item.Name} is still installed.") : (true, null);

            default:
                if (item.Id.Equals(RemovalScriptMarkers.EdgeWebViewItemId, StringComparison.OrdinalIgnoreCase))
                {
                    var webViewRoot = Path.Combine(_programFilesX86, @"Microsoft\EdgeWebView\Application");
                    return SafeDirectoryExists(webViewRoot) ? (false, $"{item.Name} is still installed.") : (true, null);
                }

                return item.DetectionPaths.Count > 0 && filePresent ? (false, $"{item.Name} is still installed.") : (true, null);
        }
    }

    private bool SafePathExists(string rawPath)
    {
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(rawPath);
            return expanded.Length > 0 && !expanded.Contains('%') && _pathExists(expanded);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool SafeDirectoryExists(string path)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(path) && _directoryExists(path);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async Task<(bool Success, string Message)> RunPowerShellAsync(string script, CancellationToken cancellationToken)
    {
        var arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + script))}";
        var result = await _runner.RunAsync(_powershellPath, arguments, null, null, cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0 && string.IsNullOrWhiteSpace(result.StandardError)
            ? (true, "")
            : (result.ExitCode == 0, WinGetOutputParser.ExtractDiagnosticLine(result.StandardError) ?? result.StandardError.Trim());
    }
}

internal static class KeepRemovedStateExtensions
{
    public static bool ContainsAny(this KeepRemovedState state, IEnumerable<string> itemIds)
        => itemIds.Any(state.Contains);
}
