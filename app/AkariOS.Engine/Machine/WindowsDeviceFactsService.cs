using System.Management;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;

namespace AkariOS.Foundation.Engine.Machine;

/// <summary>
/// Live read-only device facts for Home: OS name/edition/build, device name, CPU, RAM and GPU.
/// Guarded by <see cref="LiveSystemGuard"/>; tests always use the fake service.
/// </summary>
public sealed class WindowsDeviceFactsService : IDeviceFactsService
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string CpuKey = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";

    private readonly IRegistryStore _registry;

    public WindowsDeviceFactsService(IRegistryStore registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        LiveSystemGuard.ThrowIfUnderTest("create live device facts service");
    }

    public Task<DeviceFacts> GetAsync(CancellationToken cancellationToken = default)
    {
        LiveSystemGuard.ThrowIfUnderTest("read live device facts");
        return Task.Run(() => Read(cancellationToken), cancellationToken);
    }

    private DeviceFacts Read(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var errors = new List<string>();
        var deviceName = Environment.MachineName;

        string productName = string.Empty, edition = string.Empty, displayVersion = string.Empty, cpu = string.Empty;
        int build = 0, ubr = 0;

        try
        {
            if (_registry.GetValue(CoreRegistryHive.HKLM, CurrentVersionKey, "ProductName")?.Data is string pn)
            {
                productName = pn;
            }

            if (_registry.GetValue(CoreRegistryHive.HKLM, CurrentVersionKey, "DisplayVersion")?.Data is string dv)
            {
                displayVersion = dv;
            }

            var buildText = _registry.GetValue(CoreRegistryHive.HKLM, CurrentVersionKey, "CurrentBuildNumber")?.Data as string;
            if (int.TryParse(buildText, out var parsedBuild))
            {
                build = parsedBuild;
            }

            if (_registry.GetValue(CoreRegistryHive.HKLM, CurrentVersionKey, "UBR")?.Data is uint ubrValue)
            {
                ubr = (int)ubrValue;
            }

            if (_registry.GetValue(CoreRegistryHive.HKLM, CurrentVersionKey, "EditionID")?.Data is string editionId)
            {
                edition = NormalizeEdition(editionId);
            }

            if (_registry.GetValue(CoreRegistryHive.HKLM, CpuKey, "ProcessorNameString")?.Data is string cpuName)
            {
                cpu = cpuName.Trim();
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Some system details could not be read: {ex.Message}");
        }

        var osName = DeviceFactsFormatter.NormalizeOsName(productName, edition, build);
        var memory = ReadTotalMemory(errors, cancellationToken);
        var gpus = ReadGpuNames(errors, cancellationToken);
        var error = errors.Count == 0 ? null : string.Join(" ", errors.Distinct());

        return new DeviceFacts(deviceName, osName, edition, build, displayVersion, ubr > 0 ? ubr : null, cpu, memory, gpus, error);
    }

    private static ulong ReadTotalMemory(List<string> errors, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref status))
            {
                return status.TotalPhys;
            }

            errors.Add("Total memory could not be read.");
        }
        catch (Exception ex)
        {
            errors.Add($"Total memory could not be read: {ex.Message}");
        }

        return 0;
    }

    private static IReadOnlyList<string> ReadGpuNames(List<string> errors, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
            var names = new List<string>();
            foreach (var item in searcher.Get())
            {
                using var obj = item as ManagementObject;
                var name = obj?["Name"]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(name)
                    && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    names.Add(name);
                }
            }

            return names;
        }
        catch (Exception ex)
        {
            errors.Add($"Graphics adapter could not be read: {ex.Message}");
            return [];
        }
    }

    private static string NormalizeEdition(string editionId)
    {
        if (editionId.StartsWith("Core", StringComparison.OrdinalIgnoreCase))
        {
            return "Home";
        }

        if (editionId.StartsWith("Professional", StringComparison.OrdinalIgnoreCase))
        {
            return "Pro";
        }

        return editionId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
