using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Live System Protection state, WMI enable/disable/lookup and shadow-storage management.</summary>
public sealed class SystemRestoreEnvironment : ISystemRestoreEnvironment
{
    private const string RestorePointClientGuid = "{09F7EDC5-294E-4180-AF6A-FB0E6A0E9513}";
    private const string SppClientsKeyPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SPP\Clients";
    private const string SystemRestorePolicyKeyPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore";
    private const string DisableSrValueName = "DisableSR";
    private const int VolumeNameBufferLength = 50;
    private const double MinFreeStoragePercent = 15.0;

    private readonly IRegistryAccess _registry;
    private readonly IProcessLauncher _launcher;
    private readonly IAkariLogService _log;
    private readonly Lazy<string?> _cDeviceId;

    public SystemRestoreEnvironment(IRegistryAccess registry, IProcessLauncher launcher, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("manage System Restore");
        _cDeviceId = new Lazy<string?>(QueryCDeviceId, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string SystemDriveRoot => (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:") + "\\";

    public bool IsEnabledForC()
    {
        try
        {
            if (_registry.GetValue(SystemRestorePolicyKeyPath, DisableSrValueName) is int policy && policy == 1)
            {
                _log.Info("DisableSR group policy is set; System Restore reports disabled.");
                return false;
            }

            var deviceId = _cDeviceId.Value;
            if (string.IsNullOrEmpty(deviceId))
            {
                _log.Warning("Could not resolve the C: volume device ID; System Restore reports disabled.");
                return false;
            }

            if (_registry.GetValue(SppClientsKeyPath, RestorePointClientGuid) is not string[] entries)
            {
                _log.Info("SPP\\Clients value is missing or not REG_MULTI_SZ; System Restore reports disabled.");
                return false;
            }

            var enabled = entries.Any(entry => !string.IsNullOrEmpty(entry) && entry.StartsWith(deviceId, StringComparison.OrdinalIgnoreCase));
            _log.Info($"System Restore enabled for C: = {enabled}.");
            return enabled;
        }
        catch (Exception ex)
        {
            _log.Warning($"Checking whether System Restore is enabled failed: {ex.Message}");
            return false;
        }
    }

    public async Task<bool> EnableForCAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await InvokeSystemRestoreMethodAsync("Enable").ConfigureAwait(false);
            _log.Info("System Restore enabled via WMI.");
            await RunVssAdminAsync($"Resize ShadowStorage /For={SystemDriveRoot} /On={SystemDriveRoot} /MaxSize=20GB", cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to enable System Restore: {ex.Message}", ex);
            return false;
        }
    }

    public async Task DisableForCAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await InvokeSystemRestoreMethodAsync("Disable").ConfigureAwait(false);
            _log.Info("System Restore turned back off.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to turn System Restore back off: {ex.Message}", ex);
        }
    }

    public Task<DateTime?> FindRestorePointAsync(string description, CancellationToken cancellationToken = default)
        => Task.Run<DateTime?>(() =>
        {
            try
            {
                var escaped = description.Replace("'", "\\'");
                using var searcher = new ManagementObjectSearcher(
                    @"root\default",
                    $"SELECT CreationTime FROM SystemRestore WHERE Description = '{escaped}'");
                using var results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        var raw = item["CreationTime"]?.ToString();
                        return raw is not null ? ManagementDateTimeConverter.ToDateTime(raw) : DateTime.Now;
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                _log.Error($"Error querying for restore point '{description}': {ex.Message}", ex);
                return null;
            }
        }, cancellationToken);

    public async Task EnsureSufficientShadowStorageAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _launcher.RunAsync(
                "vssadmin",
                $"list shadowstorage /For={SystemDriveRoot}",
                null,
                cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                _log.Warning("Could not query shadow storage usage; skipping the resize check.");
                return;
            }

            if (!ShadowStorageParser.TryParse(result.StandardOutput, out var usedBytes, out var maxBytes))
            {
                _log.Warning("Could not parse shadow storage values; skipping the resize check.");
                return;
            }

            var freePercent = (1.0 - (double)usedBytes / maxBytes) * 100.0;
            _log.Info($"Shadow storage: used {usedBytes / (1024 * 1024)} MB / max {maxBytes / (1024 * 1024)} MB ({freePercent:F1}% free).");
            if (freePercent >= MinFreeStoragePercent)
            {
                return;
            }

            var newMaxGb = Math.Clamp(maxBytes * 2 / (1024L * 1024 * 1024), 1, 64);
            _log.Info($"Shadow storage nearly full ({freePercent:F1}% free); resizing max to {newMaxGb} GB.");
            await RunVssAdminAsync(
                $"Resize ShadowStorage /For={SystemDriveRoot} /On={SystemDriveRoot} /MaxSize={newMaxGb}GB",
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Warning($"Shadow storage check failed: {ex.Message}");
        }
    }

    private async Task RunVssAdminAsync(string arguments, CancellationToken cancellationToken)
        => await _launcher.RunAsync("vssadmin", arguments, null, cancellationToken).ConfigureAwait(false);

    private Task InvokeSystemRestoreMethodAsync(string method)
        => Task.Run(() =>
        {
            using var restoreClass = new ManagementClass(@"root\default", "SystemRestore", null);
            using var parameters = restoreClass.GetMethodParameters(method);
            parameters["Drive"] = SystemDriveRoot;
            using var result = restoreClass.InvokeMethod(method, parameters, null);
        });

    private string? QueryCDeviceId() => QueryCDeviceIdNative() ?? QueryCDeviceIdFromWmi();

    private string? QueryCDeviceIdNative()
    {
        try
        {
            var buffer = new StringBuilder(VolumeNameBufferLength);
            return GetVolumeNameForVolumeMountPointW(SystemDriveRoot, buffer, VolumeNameBufferLength)
                ? buffer.ToString()
                : null;
        }
        catch (Exception ex)
        {
            _log.Info($"Native C: volume lookup failed: {ex.Message}");
            return null;
        }
    }

    private string? QueryCDeviceIdFromWmi()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\cimv2",
                "SELECT DeviceID FROM Win32_Volume WHERE DriveLetter='C:'");
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    return item["DeviceID"] as string;
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _log.Warning($"WMI C: volume lookup failed: {ex.Message}");
            return null;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(
        string volumeMountPoint,
        StringBuilder volumeName,
        uint bufferLength);
}

/// <summary>Parses <c>vssadmin list shadowstorage</c> usage lines into byte counts.</summary>
public static class ShadowStorageParser
{
    private static readonly Regex LinePattern = new(
        @"^\s*(?<label>Used Shadow Copy Storage space|Maximum Shadow Copy Storage space):\s*(?<value>.*)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ValuePattern = new(
        @"^(?<number>\d+(?:\.\d+)?)\s*(?<unit>KB|MB|GB|TB)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool TryParse(string output, out long usedBytes, out long maxBytes)
    {
        usedBytes = -1;
        maxBytes = -1;

        foreach (var rawLine in output.Split('\n'))
        {
            var match = LinePattern.Match(rawLine.Trim());
            if (!match.Success)
            {
                continue;
            }

            var bytes = ParseSize(match.Groups["value"].Value);
            if (match.Groups["label"].Value.StartsWith("Used", StringComparison.OrdinalIgnoreCase))
            {
                usedBytes = bytes;
            }
            else
            {
                maxBytes = bytes;
            }
        }

        return usedBytes >= 0 && maxBytes > 0;
    }

    private static long ParseSize(string text)
    {
        var match = ValuePattern.Match(text.Trim());
        if (!match.Success
            || !double.TryParse(match.Groups["number"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return -1;
        }

        var multiplier = match.Groups["unit"].Value.ToUpperInvariant() switch
        {
            "KB" => 1024L,
            "MB" => 1024L * 1024,
            "GB" => 1024L * 1024 * 1024,
            "TB" => 1024L * 1024 * 1024 * 1024,
            _ => -1L,
        };

        return multiplier < 0 ? -1 : (long)(number * multiplier);
    }
}
