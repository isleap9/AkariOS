using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AkariOS.App.Shell;

/// <summary>One live read of the Dashboard's numbers (native 1.9's SysStats).</summary>
public sealed record SystemStats(
    int CpuLoad,
    double RamUsedGb,
    double RamTotalGb,
    int RamPercent,
    int Processes,
    string Os,
    string Cpu,
    string Gpu,
    int DiskUsedGb,
    int DiskFreeGb,
    int DiskPercent);

/// <summary>The Dashboard's stats reader; tests leave it out and see zeroes.</summary>
public interface ISystemStats
{
    SystemStats Read();
}

/// <summary>The live one: Windows' own calls and the registry, as native/src/system.rs.</summary>
public sealed class LiveSystemStats : ISystemStats
{
    private (ulong Idle, ulong Kernel, ulong User)? _lastCpu;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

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

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceExW(string path, out ulong available, out ulong total, out ulong free);

    private static ulong Value(FileTime t) => ((ulong)t.High << 32) | t.Low;

    private int CpuLoad()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        var now = (Value(idle), Value(kernel), Value(user));
        double load;
        if (_lastCpu is { } last)
        {
            var dIdle = now.Item1 - last.Idle;
            var dKernel = now.Item2 - last.Kernel;
            var dUser = now.Item3 - last.User;
            var total = dKernel + dUser;
            load = total == 0 ? 0 : 100.0 * (total - dIdle) / total;
        }
        else
        {
            var total = now.Item2 + now.Item3;
            load = total == 0 ? 0 : 100.0 * (total - now.Item1) / total;
        }
        _lastCpu = now;
        return (int)Math.Clamp(Math.Round(load), 0, 100);
    }

    private static MemoryStatusEx Memory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        _ = GlobalMemoryStatusEx(ref status);
        return status;
    }

    private static int Processes()
    {
        try { return Process.GetProcesses().Length; }
        catch { return 0; }
    }

    private static (int Used, int Free, int Percent) Disk()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            if (!GetDiskFreeSpaceExW(root, out var available, out var total, out var free) || total == 0) return (0, 0, 0);
            const double gb = 1024.0 * 1024 * 1024;
            var usedGb = (total - available) / gb;
            var freeGb = free / gb;
            var percent = (int)Math.Round(usedGb / (total / gb) * 100);
            return ((int)Math.Round(usedGb), (int)Math.Round(freeGb), percent);
        }
        catch { return (0, 0, 0); }
    }

    private static string Reg(string path, string name)
    {
        try { return Registry.LocalMachine.OpenSubKey(path)?.GetValue(name) as string ?? ""; }
        catch { return ""; }
    }

    private static string OsName()
    {
        const string path = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        var product = Reg(path, "ProductName").Trim();
        if (product.Length == 0) product = "Windows";
        if (int.TryParse(Reg(path, "CurrentBuild"), out var build) && build >= 22000 && product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
            product = "Windows 11" + product["Windows 10".Length..];
        return product;
    }

    private static string CpuName()
    {
        var raw = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
        if (string.IsNullOrWhiteSpace(raw)) raw = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "";
        raw = string.Join(" ", raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return raw.Length > 0 ? raw : "Unknown processor";
    }

    private static string GpuName()
    {
        var names = new List<string>();
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (key is not null)
            {
                foreach (var sub in key.GetSubKeyNames())
                {
                    if (sub.Length != 4 || !sub.All(char.IsAsciiDigit)) continue;
                    using var adapter = key.OpenSubKey(sub);
                    if (adapter?.GetValue("DriverDesc") is not string raw) continue;
                    var desc = raw.Trim();
                    if (desc.Length > 0 && !names.Contains(desc, StringComparer.OrdinalIgnoreCase)) names.Add(desc);
                }
            }
        }
        catch { }
        return names.Count > 0 ? string.Join(" + ", names) : "Graphics";
    }

    public SystemStats Read()
    {
        const double gb = 1024.0 * 1024 * 1024;
        var mem = Memory();
        var totalGb = mem.TotalPhys / gb;
        var usedGb = (mem.TotalPhys - mem.AvailPhys) / gb;
        var used = Math.Round(usedGb, 1);
        var total = Math.Round(totalGb, 1);
        var percent = mem.TotalPhys > 0 ? (int)Math.Round(usedGb / totalGb * 100) : 0;
        var (diskUsed, diskFree, diskPercent) = Disk();
        return new SystemStats(CpuLoad(), used, total, percent, Processes(), OsName(), CpuName(), GpuName(), diskUsed, diskFree, diskPercent);
    }
}
