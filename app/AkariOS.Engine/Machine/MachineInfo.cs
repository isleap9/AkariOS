using System.Management;
using System.Text.RegularExpressions;
using AkariOS.Core.Data;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Machine;

public enum Chassis { Desktop, Laptop }

/// <summary>A display adapter's driver key (Class\{4d36e968-...}\0000): per-GPU Tweaks write under Path.</summary>
public sealed record Gpu(string Path, string Name, string Vendor);

/// <summary>What this PC is (src/Core/System.ps1), for Requires and for Tweaks.</summary>
public interface ISystemInfo
{
    /// <summary>The Windows build (Windows 11 from 22000).</summary>
    int Build { get; }

    /// <summary>The registry's EditionID: Core* = Home; Professional, Enterprise, ... ('' when it can't be read).</summary>
    string Edition { get; }

    Chassis Chassis { get; }

    IReadOnlyList<Gpu> Gpus { get; }

    /// <summary>The display adapters' device instance ids (PCI\VEN_...), for values under Enum\&lt;id&gt;.</summary>
    IReadOnlyList<string> GpuDevices { get; }

    /// <summary>The Windows version this PC runs (DisplayVersion: 24H2, 22H2…), null when it doesn't say.</summary>
    string? DisplayVersion => null;
}

/// <summary>The WMI reads: the chassis types, the display devices; for the Tools checks (N8) the board, the BIOS and the
/// lettered drives (null / none: unknown). The real one is <see cref="WmiHardware"/>.</summary>
public interface IHardware
{
    IReadOnlyList<int> ChassisTypes();

    IReadOnlyList<string> DisplayDeviceIds();

    BoardInfo? Board() => null;

    BiosInfo? Bios() => null;

    /// <summary>Drives with a letter and a size, by letter (Get-Volume's with a DriveLetter and a Size).</summary>
    IReadOnlyList<VolumeInfo> Volumes() => [];

    /// <summary>Home's "This PC" (PcFacts): the graphics cards and what they draw, the memory installed, the disks.</summary>
    IReadOnlyList<GraphicsInfo> Graphics() => [];

    long MemoryBytes() => 0;

    IReadOnlyList<DiskInfo> Disks() => [];
}

/// <summary>
/// This PC through the registry engine (the edition, the GPUs' driver keys: tests point it at a test key) and
/// <see cref="IHardware"/> (WMI). Each is read once, as the PowerShell app reads the chassis once.
/// </summary>
public sealed partial class MachineInfo : ISystemInfo
{
    public const string GpuClass = @"HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    // portable, laptop, notebook, hand held, docking station, sub notebook, expansion chassis... (SMBIOS chassis types)
    private static readonly int[] Portable = [8, 9, 10, 11, 12, 14, 18, 21, 30, 31, 32];

    private readonly Lazy<string> _edition;
    private readonly Lazy<Chassis> _chassis;
    private readonly Lazy<IReadOnlyList<Gpu>> _gpus;
    private readonly Lazy<IReadOnlyList<string>> _devices;
    private readonly Lazy<string?> _displayVersion;

    public MachineInfo(RegistryEngine registry, IHardware hardware, int? build = null)
    {
        Build = build ?? Environment.OSVersion.Version.Build;
        _edition = new(() => DataValues.Text(registry.GetValue(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID")) ?? "");
        _chassis = new(() => Safe(hardware.ChassisTypes).Any(Portable.Contains) ? Chassis.Laptop : Chassis.Desktop);
        _gpus = new(() => ReadGpus(registry));
        _devices = new(() => Safe(hardware.DisplayDeviceIds));
        _displayVersion = new(() => DataValues.Text(registry.GetValue(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion")) is { Length: > 0 } v ? v : null);
    }

    public int Build { get; }
    public string Edition => _edition.Value;
    public Chassis Chassis => _chassis.Value;
    public IReadOnlyList<Gpu> Gpus => _gpus.Value;
    public IReadOnlyList<string> GpuDevices => _devices.Value;
    public string? DisplayVersion => _displayVersion.Value;

    private static IReadOnlyList<T> Safe<T>(Func<IReadOnlyList<T>> read)
    {
        try { return read(); }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { return []; }
    }

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex AdapterKey();

    private static List<Gpu> ReadGpus(RegistryEngine reg) =>
        reg.SubKeys(GpuClass).Where(k => AdapterKey().IsMatch(k)).Order(StringComparer.Ordinal).Select(k =>
        {
            var path = $@"{GpuClass}\{k}";
            var provider = DataValues.Text(reg.GetValue(path, "ProviderName")) ?? "";
            var desc = DataValues.Text(reg.GetValue(path, "DriverDesc")) ?? "";
            return new Gpu(path, desc, VendorOf($"{provider} {desc}"));
        }).ToList();

    /// <summary>NVIDIA, AMD, Intel or Other from a driver's provider and description (Get-AkariGpus). Pure.</summary>
    public static string VendorOf(string text) =>
        Regex.IsMatch(text, "NVIDIA", RegexOptions.IgnoreCase) ? "NVIDIA"
        : Regex.IsMatch(text, @"\bAMD\b|\bATI\b|Advanced Micro|Radeon", RegexOptions.IgnoreCase) ? "AMD"
        : Regex.IsMatch(text, "Intel", RegexOptions.IgnoreCase) ? "Intel"
        : "Other";
}

/// <summary>The real WMI reads (Win32_SystemEnclosure, Win32_PnPEntity of class Display).</summary>
public sealed class WmiHardware : IHardware
{
    public WmiHardware() => SystemGuard.Check("WMI");

    public IReadOnlyList<int> ChassisTypes()
    {
        using var s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure");
        var types = new List<int>();
        foreach (var o in s.Get())
            using (o)
                if (o["ChassisTypes"] is ushort[] t) types.AddRange(t.Select(x => (int)x));
        return types;
    }

    public IReadOnlyList<string> DisplayDeviceIds()
    {
        using var s = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Display'");
        var ids = new List<string>();
        foreach (var o in s.Get())
            using (o)
                if (o["DeviceID"] is string id) ids.Add(id);
        return ids;
    }

    public BoardInfo? Board()
    {
        using var s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
        foreach (var o in s.Get())
            using (o) return new BoardInfo(o["Manufacturer"] as string ?? "", o["Product"] as string ?? "");
        return null;
    }

    public BiosInfo? Bios()
    {
        using var s = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS");
        foreach (var o in s.Get())
            using (o)
                return new BiosInfo(o["SMBIOSBIOSVersion"] as string ?? "",
                    o["ReleaseDate"] is string d && d.Length > 0 ? ManagementDateTimeConverter.ToDateTime(d) : null);
        return null;
    }

    private static List<T> Query<T>(string wql, Func<ManagementBaseObject, T> read)
    {
        using var s = new ManagementObjectSearcher(wql);
        var list = new List<T>();
        foreach (var o in s.Get())
            using (o) list.Add(read(o));
        return list;
    }

    public IReadOnlyList<GraphicsInfo> Graphics() => Query("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController",
        o => new GraphicsInfo(o["Name"] as string ?? "", (int)(o["CurrentHorizontalResolution"] as uint? ?? 0), (int)(o["CurrentVerticalResolution"] as uint? ?? 0),
            (int)(o["CurrentRefreshRate"] as uint? ?? 0)));

    public long MemoryBytes() => Query("SELECT Capacity FROM Win32_PhysicalMemory", o => (long)(o["Capacity"] as ulong? ?? 0)).Sum();

    public IReadOnlyList<DiskInfo> Disks() => Query("SELECT Model, Size, Index FROM Win32_DiskDrive",
        o => (Index: o["Index"] as uint? ?? 0, Disk: new DiskInfo(o["Model"] as string ?? "", (long)(o["Size"] as ulong? ?? 0)))).OrderBy(d => d.Index).Select(d => d.Disk).ToList();

    public IReadOnlyList<VolumeInfo> Volumes() => DriveInfo.GetDrives()
        .Where(d => d.IsReady && d.TotalSize > 0)
        .Select(d => new VolumeInfo(char.ToUpperInvariant(d.Name[0]), d.TotalSize, d.TotalFreeSpace))
        .OrderBy(v => v.Letter).ToList();
}
