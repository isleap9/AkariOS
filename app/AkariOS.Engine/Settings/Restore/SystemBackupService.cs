using AkariOS.Core.Registry;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Native restore-point creation/removal (SRSetRestorePointW / SRRemoveRestorePoint).</summary>
public interface ISystemRestorePointApi
{
    (bool Success, int StatusCode, uint? SequenceNumber) CreateRestorePoint(string description);

    int RemoveRestorePoint(uint sequenceNumber);
}

/// <summary>System Protection state, WMI restore-point lookup and shadow-storage sizing for the system drive.</summary>
public interface ISystemRestoreEnvironment
{
    string SystemDriveRoot { get; }

    bool IsEnabledForC();

    Task<bool> EnableForCAsync(CancellationToken cancellationToken = default);

    Task DisableForCAsync(CancellationToken cancellationToken = default);

    Task<DateTime?> FindRestorePointAsync(string description, CancellationToken cancellationToken = default);

    Task EnsureSufficientShadowStorageAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Creates a restore point with Winhance's safety flow: enables System Protection for the system drive when it
/// is off, ensures shadow storage has room, creates the point, verifies it appeared, and on cancellation removes
/// the point and turns protection back off when this run turned it on.
/// </summary>
public sealed class SystemBackupService : ISystemBackupService
{
    public const int MaxRetries = 10;
    public const int VerificationRetryDelayMs = 3_000;
    public const int RemovalRetryDelayMs = 500;

    private const int ErrorSuccess = 0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorServiceDisabled = 1058;
    private const int ErrorDiskFull = 112;
    private const int ErrorBadEnvironment = 10;
    private const int ErrorTimeout = 1460;
    private const int ErrorInternalError = 1359;
    private const int VssUnexpectedError = unchecked((int)0x80042302);

    private readonly ISystemRestoreEnvironment _environment;
    private readonly ISystemRestorePointApi _api;
    private readonly IAkariLogService _log;
    private readonly Func<int, CancellationToken, Task> _delay;
    private readonly Func<DateTime> _now;

    public SystemBackupService(
        ISystemRestoreEnvironment environment,
        ISystemRestorePointApi api,
        IAkariLogService log,
        Func<int, CancellationToken, Task>? delay = null,
        Func<DateTime>? now = null)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _delay = delay ?? Task.Delay;
        _now = now ?? (() => DateTime.Now);
    }

    public async Task<RestorePointOutcome> CreateRestorePointAsync(string? name = null, CancellationToken cancellationToken = default)
    {
        var turnedOn = false;
        try
        {
            var restorePointName = name ?? $"AkariOS Restore Point - {_now():yyyy-MM-dd HH:mm}";
            _log.Info($"Creating restore point '{restorePointName}'...");

            cancellationToken.ThrowIfCancellationRequested();
            if (!_environment.IsEnabledForC())
            {
                _log.Warning("System Restore is disabled for the system drive; enabling it for this restore point.");
                if (!await _environment.EnableForCAsync(cancellationToken).ConfigureAwait(false))
                {
                    _log.Error("Failed to enable System Restore.");
                    return new RestorePointOutcome(false, "System Restore could not be enabled.");
                }

                _log.Info("System Restore enabled.");
                turnedOn = true;
            }

            uint? createdSequenceNumber = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _environment.EnsureSufficientShadowStorageAsync(cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();

                var (apiSuccess, statusCode, sequenceNumber) = await Task.Run(
                    () => _api.CreateRestorePoint(restorePointName),
                    cancellationToken).ConfigureAwait(false);
                createdSequenceNumber = sequenceNumber;

                if (!apiSuccess)
                {
                    _log.Error($"Failed to create the restore point (status 0x{statusCode:X8}).");
                    return new RestorePointOutcome(false, DescribeStatus(statusCode), TurnedOnSystemRestore: turnedOn);
                }

                if (statusCode != ErrorSuccess)
                {
                    _log.Warning($"SRSetRestorePoint returned success with status code 0x{statusCode:X8}.");
                }

                _log.Info("Restore point API call succeeded; verifying creation...");
                var verifiedDate = await VerifyRestorePointCreatedAsync(restorePointName, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();

                if (verifiedDate is not null)
                {
                    _log.Info($"Verified restore point '{restorePointName}' (created {verifiedDate.Value:O}).");
                    return new RestorePointOutcome(
                        true,
                        "Restore point created and verified.",
                        RestorePointDate: verifiedDate,
                        RestorePointCreated: true,
                        TurnedOnSystemRestore: turnedOn);
                }

                _log.Error($"Restore point '{restorePointName}' could not be verified after creation.");
                return new RestorePointOutcome(
                    false,
                    "The restore point could not be verified after creation.",
                    TurnedOnSystemRestore: turnedOn);
            }
            catch (OperationCanceledException)
            {
                // Cancellation leaves the machine as it was: remove the point and turn protection back off.
                if (createdSequenceNumber is { } created)
                {
                    await RemoveRestorePointAsync(created).ConfigureAwait(false);
                }

                if (turnedOn)
                {
                    await _environment.DisableForCAsync(CancellationToken.None).ConfigureAwait(false);
                }

                throw;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Error($"Error creating the restore point: {ex.Message}", ex);
            return new RestorePointOutcome(false, DescribeStatus(ex.HResult), TurnedOnSystemRestore: turnedOn);
        }
    }

    public Task TurnOffSystemRestoreAsync() => _environment.DisableForCAsync();

    /// <summary>Maps restore-point status codes to plain-English reasons.</summary>
    public static string DescribeStatus(int statusCode) => statusCode switch
    {
        ErrorServiceDisabled => "The Volume Shadow Copy service is disabled.",
        ErrorDiskFull => "There is not enough free disk space for a restore point.",
        ErrorBadEnvironment => "Restore points cannot be created in Safe Mode.",
        ErrorTimeout => "Creating the restore point timed out.",
        ErrorInternalError => "Windows reported an internal error while creating the restore point.",
        VssUnexpectedError => "The Volume Shadow Copy service returned an unexpected error.",
        _ => $"Windows error 0x{statusCode:X8}.",
    };

    private async Task<DateTime?> VerifyRestorePointCreatedAsync(string description, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _delay(VerificationRetryDelayMs, cancellationToken).ConfigureAwait(false);
            var found = await _environment.FindRestorePointAsync(description, cancellationToken).ConfigureAwait(false);
            _log.Info(found is not null
                ? $"Restore point verified on attempt {attempt}/{MaxRetries}."
                : $"Restore point not yet visible (attempt {attempt}/{MaxRetries}); retrying...");
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private async Task RemoveRestorePointAsync(uint sequenceNumber)
    {
        try
        {
            int? status = null;
            for (var attempt = 1; attempt <= MaxRetries; attempt++)
            {
                await _delay(RemovalRetryDelayMs, CancellationToken.None).ConfigureAwait(false);
                var removal = await Task.Run(() => _api.RemoveRestorePoint(sequenceNumber)).ConfigureAwait(false);
                if (removal == ErrorFileNotFound)
                {
                    // Windows registers the point asynchronously; "not found yet" is retried, not treated as done.
                    continue;
                }

                status = removal;
                break;
            }

            status ??= ErrorFileNotFound;
            if (status == ErrorSuccess)
            {
                _log.Info($"Restore point cancelled; removed restore point {sequenceNumber}.");
            }
            else
            {
                _log.Error($"Failed to remove restore point {sequenceNumber} after cancel (status {status}).");
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to remove restore point {sequenceNumber} after cancel: {ex.Message}");
        }
    }
}

/// <summary>Native SRSetRestorePointW wiring with the 24-hour frequency limit lifted only for the call.</summary>
public sealed class NativeSystemRestorePointApi : ISystemRestorePointApi
{
    public const string SystemRestoreKeyPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    public const string FrequencyValueName = "SystemRestorePointCreationFrequency";
    public const int MaxDescriptionLength = 255;

    private const int BeginSystemChange = 100;
    private const int ModifySettings = 12;

    private readonly IRegistryAccess _registry;
    private readonly IAkariLogService _log;

    public NativeSystemRestorePointApi(IRegistryAccess registry, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("create native restore points");
    }

    public (bool Success, int StatusCode, uint? SequenceNumber) CreateRestorePoint(string description)
        => WithFrequencyLimitLifted(limitLifted =>
        {
            var info = new RestorePointInfo
            {
                EventType = BeginSystemChange,
                RestorePointType = ModifySettings,
                SequenceNumber = 0,
                Description = TruncateDescription(description),
            };

            var success = SRSetRestorePointW(ref info, out var status);
            uint? sequenceNumber = success && limitLifted && status.SequenceNumber > 0
                ? unchecked((uint)status.SequenceNumber)
                : null;
            return (success, status.Status, sequenceNumber);
        });

    public int RemoveRestorePoint(uint sequenceNumber) => SRRemoveRestorePoint(sequenceNumber);

    /// <summary>Creates points even within Windows' 24-hour throttle by zeroing the frequency value for one call.</summary>
    public T WithFrequencyLimitLifted<T>(Func<bool, T> call)
        => new RestorePointFrequencyGuard(_registry, _log).WithFrequencyLimitLifted(call);

    public static string TruncateDescription(string description)
        => description.Length <= MaxDescriptionLength ? description : description[..MaxDescriptionLength];

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RestorePointInfo
    {
        public int EventType;
        public int RestorePointType;
        public long SequenceNumber;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Description;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StateManagerStatus
    {
        public int Status;
        public long SequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SRSetRestorePointW(ref RestorePointInfo restorePoint, out StateManagerStatus status);

    [DllImport("srclient.dll")]
    private static extern int SRRemoveRestorePoint(uint sequenceNumber);
}


/// <summary>
/// Lifts Windows' 24-hour restore-point creation throttle for one call: the frequency value is zeroed, then the
/// user's value (or its absence) is put back. Pure logic over <see cref="IRegistryAccess"/>.
/// </summary>
public sealed class RestorePointFrequencyGuard
{
    public const string SystemRestoreKeyPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    public const string FrequencyValueName = "SystemRestorePointCreationFrequency";

    private readonly IRegistryAccess _registry;
    private readonly IAkariLogService _log;

    public RestorePointFrequencyGuard(IRegistryAccess registry, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public T WithFrequencyLimitLifted<T>(Func<bool, T> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        var previous = _registry.GetValue(SystemRestoreKeyPath, FrequencyValueName);
        if (previous is 0)
        {
            return call(true);
        }

        // Only a DWORD can be restored exactly, so any other kind is left alone.
        if (previous is not (null or int))
        {
            return call(false);
        }

        if (!_registry.SetValue(SystemRestoreKeyPath, FrequencyValueName, 0, RegistryValueType.DWord))
        {
            _log.Warning("Could not lift the restore point frequency limit.");
            return call(false);
        }

        try
        {
            return call(true);
        }
        finally
        {
            var restored = previous is int value
                ? _registry.SetValue(SystemRestoreKeyPath, FrequencyValueName, value, RegistryValueType.DWord)
                : _registry.DeleteValue(SystemRestoreKeyPath, FrequencyValueName);
            if (!restored)
            {
                _log.Warning("Could not restore the restore point frequency limit.");
            }
        }
    }
}