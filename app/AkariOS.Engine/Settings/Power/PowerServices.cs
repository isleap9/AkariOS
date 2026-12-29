using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Writes power setting value indices to the active scheme and commits by re-activating it. Serializes the
/// write/commit pair and defers the commit inside a batch so a burst of writes reactivates once.
/// </summary>
public sealed class PowerCfgApplier : IPowerCfgApplier
{
    private readonly IPowerNative _native;
    private readonly IHardwareProbe _hardware;
    private readonly IAkariLogService _log;
    private readonly object _gate = new();
    private int _batchDepth;
    private bool _commitPending;

    public PowerCfgApplier(IPowerNative native, IHardwareProbe hardware, IAkariLogService log)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public IDisposable BeginBatch()
    {
        lock (_gate)
        {
            _batchDepth++;
        }

        return new BatchScope(this);
    }

    public bool WriteValueIndex(PowerCfgTarget target, PowerContext context, int value, Guid? scheme = null)
    {
        // Unknown battery state attempts the write: a wasted DC write on a desktop is harmless, a skipped one
        // on a laptop loses the setting. A named scheme always receives both contexts.
        var hasBattery = scheme is not null || (_hardware.HasBattery() ?? true);
        if (context == PowerContext.DC && !hasBattery)
        {
            _log.Info($"Skipping DC write for {target.SettingGuid}: no battery present.");
            return true;
        }

        if (!Guid.TryParse(target.SubgroupGuid, out var subgroup) || !Guid.TryParse(target.SettingGuid, out var setting))
        {
            _log.Warning($"Power setting {target.Key} has invalid GUIDs.");
            return false;
        }

        lock (_gate)
        {
            Guid schemeGuid;
            if (scheme is { } named)
            {
                schemeGuid = named;
            }
            else if (_native.GetActiveScheme() is { } active)
            {
                schemeGuid = active;
            }
            else
            {
                return false;
            }

            var writeOk = _native.WriteValueIndex(schemeGuid, subgroup, setting, context, value);

            bool commitOk;
            string commitNote;
            if (scheme is not null)
            {
                commitOk = true;
                commitNote = "not needed, inactive scheme";
            }
            else if (_batchDepth > 0)
            {
                _commitPending = true;
                commitOk = true;
                commitNote = "deferred to end of batch";
            }
            else
            {
                commitOk = _native.SetActiveScheme(schemeGuid);
                commitNote = commitOk ? "committed" : "commit failed";
            }

            var applied = writeOk && commitOk;
            var message = $"{(applied ? "Wrote" : "Failed to write")} {context} value index {value} for setting {setting} "
                          + $"(write: {writeOk}, commit: {commitNote}).";
            if (applied)
            {
                _log.Info(message);
            }
            else
            {
                _log.Error(message);
            }

            return applied;
        }
    }

    private void EndBatch()
    {
        lock (_gate)
        {
            if (--_batchDepth > 0 || !_commitPending)
            {
                return;
            }

            _commitPending = false;
            if (_native.GetActiveScheme() is { } active && _native.SetActiveScheme(active))
            {
                _log.Info("Committed the batch's power writes with one scheme re-activation.");
            }
            else
            {
                _log.Error("Could not commit the batch's power writes.");
            }
        }
    }

    private sealed class BatchScope : IDisposable
    {
        private PowerCfgApplier? _owner;

        public BatchScope(PowerCfgApplier owner) => _owner = owner;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.EndBatch();
        }
    }
}

/// <summary>Reads active power values and installed schemes, caching the scheme list until invalidated.</summary>
public sealed class PowerSettingsReader : IPowerSettingsReader
{
    private readonly IPowerNative _native;
    private readonly object _gate = new();
    private IReadOnlyList<DynamicOption>? _plans;

    public PowerSettingsReader(IPowerNative native)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
    }

    public int? ReadValueIndex(PowerCfgTarget target, PowerContext context)
    {
        if (_native.GetActiveScheme() is not { } active
            || !Guid.TryParse(target.SubgroupGuid, out var subgroup)
            || !Guid.TryParse(target.SettingGuid, out var setting))
        {
            return null;
        }

        return _native.ReadValueIndex(active, subgroup, setting, context);
    }

    public string? ActivePlanGuid() => _native.GetActiveScheme()?.ToString("D");

    public IReadOnlyList<DynamicOption> InstalledPlans()
    {
        lock (_gate)
        {
            _plans ??= _native.ReadInstalledPlans()
                .Select(plan => new DynamicOption(
                    string.IsNullOrWhiteSpace(plan.Name) ? plan.Guid.ToString("D") : plan.Name,
                    plan.Guid.ToString("D"),
                    ExistsOnSystem: true,
                    CanDelete: !PowerPlanCatalog.IsWindowsDefault(plan.Guid.ToString("D"))))
                .ToList();
            return _plans.ToArray();
        }
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            _plans = null;
        }
    }
}

/// <summary>Exports and imports .pow scheme files; live implementation shells out for export.</summary>
public interface IPowerPlanTransfer
{
    Task<bool> ExportAsync(string filePath, string schemeGuid, CancellationToken cancellationToken = default);

    bool Import(string filePath);
}

public sealed class ProcessPowerPlanTransfer : IPowerPlanTransfer
{
    private readonly IProcessLauncher _launcher;
    private readonly IPowerNative _native;
    private readonly IAkariLogService _log;

    public ProcessPowerPlanTransfer(IProcessLauncher launcher, IPowerNative native, IAkariLogService log)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<bool> ExportAsync(string filePath, string schemeGuid, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _launcher.RunAsync(
                "powercfg",
                $"/export \"{filePath}\" {schemeGuid}",
                null,
                cancellationToken).ConfigureAwait(false);
            if (result.ExitCode == 0)
            {
                return true;
            }

            _log.Warning($"powercfg /export failed for {schemeGuid} (exit {result.ExitCode}): {result.StandardError.Trim()}");
            return false;
        }
        catch (Exception ex)
        {
            _log.Warning($"powercfg /export failed for {schemeGuid}: {ex.Message}");
            return false;
        }
    }

    public bool Import(string filePath) => _native.ImportScheme(filePath);
}

/// <summary>Restores Windows' default schemes while exporting custom schemes first and importing them back.</summary>
public interface IPowerPlanBackup
{
    Task<bool> RestoreDefaultsPreservingCustomAsync(
        IReadOnlyList<DynamicOption> installedPlans,
        CancellationToken cancellationToken = default);
}

public sealed class PowerPlanBackupService : IPowerPlanBackup
{
    private readonly IPowerPlanTransfer _transfer;
    private readonly IPowerNative _native;
    private readonly IAkariLogService _log;
    private readonly Func<int, CancellationToken, Task> _delay;
    private readonly string _backupRoot;

    public PowerPlanBackupService(
        IPowerPlanTransfer transfer,
        IPowerNative native,
        IAkariLogService log,
        Func<int, CancellationToken, Task>? delay = null,
        string? backupRoot = null)
    {
        _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _delay = delay ?? Task.Delay;
        _backupRoot = backupRoot ?? Path.Combine(Path.GetTempPath(), "AkariOS", "PowerPlanBackup");
    }

    public async Task<bool> RestoreDefaultsPreservingCustomAsync(
        IReadOnlyList<DynamicOption> installedPlans,
        CancellationToken cancellationToken = default)
    {
        var folder = Path.Combine(_backupRoot, Guid.NewGuid().ToString("N"));
        var exported = new List<string>();
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var plan in installedPlans.Where(plan => !PowerPlanCatalog.IsWindowsDefault(plan.Value)))
            {
                var file = Path.Combine(folder, $"{plan.Value}.pow");
                if (await _transfer.ExportAsync(file, plan.Value, cancellationToken).ConfigureAwait(false))
                {
                    exported.Add(file);
                }
            }

            if (!_native.RestoreDefaultSchemes())
            {
                _log.Error("PowerRestoreDefaultPowerSchemes failed.");
                return false;
            }

            await _delay(1000, cancellationToken).ConfigureAwait(false);

            foreach (var file in exported)
            {
                if (!_transfer.Import(file))
                {
                    _log.Warning($"Could not re-import custom power plan '{Path.GetFileNameWithoutExtension(file)}'.");
                }
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Error($"Restoring default power plans failed: {ex.Message}", ex);
            return false;
        }
        finally
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warning($"Could not remove power plan backup folder '{folder}': {ex.Message}");
            }
        }
    }
}

/// <summary>
/// Activates a power scheme by GUID. An installed scheme is simply activated; a missing built-in scheme is
/// imported (Windows defaults are restored with custom plans preserved, hidden schemes are duplicated); any other
/// GUID is created by duplicating Balanced.
/// </summary>
public sealed class PowerPlanActivator : IPowerPlanActivator
{
    private readonly IPowerNative _native;
    private readonly IPowerSettingsReader _reader;
    private readonly IPowerPlanBackup _backup;
    private readonly IAkariLogService _log;
    private readonly Func<int, CancellationToken, Task> _delay;

    public PowerPlanActivator(
        IPowerNative native,
        IPowerSettingsReader reader,
        IPowerPlanBackup backup,
        IAkariLogService log,
        Func<int, CancellationToken, Task>? delay = null)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _backup = backup ?? throw new ArgumentNullException(nameof(backup));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _delay = delay ?? Task.Delay;
    }

    public async Task<(bool Success, string ActivatedGuid)> EnsureActivatedAsync(
        string powerPlanGuid,
        string? planName = null,
        CancellationToken cancellationToken = default)
    {
        var label = planName ?? powerPlanGuid;
        if (string.IsNullOrWhiteSpace(powerPlanGuid))
        {
            throw new ArgumentException("Power plan GUID cannot be null or empty.", nameof(powerPlanGuid));
        }

        if (!Guid.TryParse(powerPlanGuid, out var requestedGuid))
        {
            _log.Error($"Power plan GUID '{powerPlanGuid}' is not valid.");
            return (false, powerPlanGuid);
        }

        _log.Info($"Applying power plan {label} ({powerPlanGuid}).");
        var plans = _reader.InstalledPlans();
        var exists = plans.Any(plan => string.Equals(plan.Value, powerPlanGuid, StringComparison.OrdinalIgnoreCase));
        if (exists)
        {
            return (await SetActiveCoreAsync(powerPlanGuid, cancellationToken).ConfigureAwait(false), powerPlanGuid);
        }

        var predefined = PowerPlanCatalog.Find(powerPlanGuid);
        if (predefined is not null)
        {
            _log.Warning($"Power plan '{predefined.Name}' ({powerPlanGuid}) is not installed; importing it.");
            if (predefined.IsWindowsDefault)
            {
                var restored = await _backup.RestoreDefaultsPreservingCustomAsync(plans, cancellationToken).ConfigureAwait(false);
                _reader.Invalidate();
                if (!restored)
                {
                    return (false, predefined.Guid);
                }

                await _delay(1000, cancellationToken).ConfigureAwait(false);
                var present = _reader.InstalledPlans().Any(plan => string.Equals(plan.Value, predefined.Guid, StringComparison.OrdinalIgnoreCase));
                if (!present)
                {
                    _log.Error($"Windows default plan '{predefined.Name}' was not present after restoring defaults.");
                    return (false, predefined.Guid);
                }

                return (await SetActiveCoreAsync(predefined.Guid, cancellationToken).ConfigureAwait(false), predefined.Guid);
            }

            // Hidden predefined schemes (Ultimate Performance) are duplicated from the Windows scheme by GUID.
            if (!_native.DuplicateScheme(requestedGuid, null, out var created) || created == Guid.Empty)
            {
                _log.Error($"Could not create power plan '{predefined.Name}' from its Windows definition.");
                return (false, predefined.Guid);
            }

            _native.WriteFriendlyName(created, predefined.Name);
            if (!string.IsNullOrEmpty(predefined.Description))
            {
                _native.WriteDescription(created, predefined.Description);
            }

            _reader.Invalidate();
            var createdGuid = created.ToString("D");
            return (await SetActiveCoreAsync(createdGuid, cancellationToken).ConfigureAwait(false), createdGuid);
        }

        // Custom plan: creating by duplicating Balanced, the scheme every Windows install has.
        _native.DeleteScheme(requestedGuid);
        var duplicateSource = Guid.Parse(PowerPlanCatalog.BalancedGuid);
        if (!_native.DuplicateScheme(duplicateSource, requestedGuid, out var customGuid) || customGuid == Guid.Empty)
        {
            _log.Error($"Could not create custom power plan '{label}' with GUID {powerPlanGuid}.");
            return (false, powerPlanGuid);
        }

        var actualGuid = customGuid.ToString("D");
        if (!string.Equals(actualGuid, powerPlanGuid, StringComparison.OrdinalIgnoreCase))
        {
            _log.Warning($"Windows assigned power plan GUID {actualGuid} instead of requested {powerPlanGuid}.");
        }

        _native.WriteFriendlyName(customGuid, label);
        _reader.Invalidate();
        return (await SetActiveCoreAsync(actualGuid, cancellationToken).ConfigureAwait(false), actualGuid);
    }

    public async Task<bool> SetActiveAsync(string powerPlanGuid, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return await SetActiveCoreAsync(powerPlanGuid, cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> SetActiveCoreAsync(string powerPlanGuid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Guid.TryParse(powerPlanGuid, out var scheme))
        {
            _log.Warning($"Power plan GUID '{powerPlanGuid}' is not valid.");
            return Task.FromResult(false);
        }

        if (_native.GetActiveScheme() == scheme)
        {
            _log.Info($"Power plan {powerPlanGuid} is already active.");
            return Task.FromResult(true);
        }

        var ok = _native.SetActiveScheme(scheme);
        if (ok)
        {
            _reader.Invalidate();
        }
        else
        {
            _log.Warning($"Activating power plan {powerPlanGuid} failed.");
        }

        return Task.FromResult(ok);
    }
}
