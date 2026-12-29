using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AkariOS.Core.Machine;

namespace AkariOS.Core.Gpus;

public enum GpuVendor { Nvidia, Amd, Intel }

/// <summary>What Windows holds about a connected display adapter, as read; null where it has nothing.</summary>
public sealed record GpuAdapter(string InstanceId, string? Name, string? DriverVersion, string? DriverDate, object? Memory,
    uint? Bus, uint? LinkSpeed, uint? LinkWidth, uint? MaxLinkSpeed, uint? MaxLinkWidth);

/// <summary>The connected display adapters. Read only.</summary>
public interface IGpuAdapters
{
    IReadOnlyList<GpuAdapter> All();
}

/// <summary>A graphics card of the Graphics page (native only, after Akari Dash's GPU page): NVIDIA, AMD or Intel.</summary>
public sealed partial record GpuCard(string InstanceId, string Name, GpuVendor Vendor, uint? Bus, IReadOnlyList<PcFact> Facts)
{
    [GeneratedRegex(@"^PCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex PciId();

    /// <summary>The card, or null for any other adapter (a virtual or basic one).</summary>
    public static GpuCard? From(GpuAdapter a)
    {
        var id = PciId().Match(a.InstanceId);
        GpuVendor? vendor = id.Groups[1].Value.ToUpperInvariant() switch { "10DE" => GpuVendor.Nvidia, "1002" => GpuVendor.Amd, "8086" => GpuVendor.Intel, _ => null };
        if (vendor is not { } v) return null;
        var facts = new List<PcFact>();
        void Add(string label, string? value)
        {
            if (value is { Length: > 0 }) facts.Add(new PcFact(label, value));
        }
        Add("Driver", Driver(v, a.DriverVersion, a.DriverDate));
        Add("Memory", Memory(a.Memory));
        Add("PCIe link", Link(a));
        Add("Hardware id", $"{id.Groups[1].Value.ToUpperInvariant()}:{id.Groups[2].Value.ToUpperInvariant()}");
        return new GpuCard(a.InstanceId, a.Name?.Trim() is { Length: > 0 } n ? n : $"{v} graphics", v, a.Bus, facts);
    }

    // NVIDIA's own number is the last five digits of Windows' version: 32.0.15.6094 is 560.94
    private static string? Driver(GpuVendor vendor, string? version, string? date)
    {
        if (string.IsNullOrWhiteSpace(version)) return null;
        var digits = new string([.. version.Where(char.IsAsciiDigit)]);
        var text = vendor == GpuVendor.Nvidia && digits.Length >= 5 ? $"{digits[^5..^2]}.{digits[^2..]} ({version})" : version;
        return DateOnly.TryParseExact(date, "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? $"{text}, {d.ToString("d", CultureInfo.CurrentCulture)}" : text;
    }

    private static string? Memory(object? value)
    {
        var bytes = value switch
        {
            long q => q,
            int d => (uint)d,
            byte[] { Length: >= 8 } b => BitConverter.ToInt64(b),
            byte[] { Length: >= 4 } b => BitConverter.ToUInt32(b),
            _ => 0L,
        };
        return bytes <= 0 ? null : bytes >= 1L << 30
            ? $"{Math.Round((double)bytes / (1L << 30), 1).ToString("0.#", CultureInfo.InvariantCulture)} GB" : $"{bytes >> 20} MB";
    }

    // link speed 1 = 2.5 GT/s (PCIe 1.0) to 6 (PCIe 6.0); cards lower it while idle, so only a narrower link is said
    private static string? Link(GpuAdapter a)
    {
        if (a.LinkSpeed is not (>= 1 and <= 6) || a.LinkWidth is null or 0) return null;
        var now = $"PCIe {a.LinkSpeed}.0 x{a.LinkWidth}";
        if (a.MaxLinkSpeed is not (>= 1 and <= 6) || a.MaxLinkWidth is null or 0) return now;
        var max = $"PCIe {a.MaxLinkSpeed}.0 x{a.MaxLinkWidth}";
        if (now == max) return now;
        return a.LinkWidth < a.MaxLinkWidth ? $"{now} now; the card supports {max}" : $"{now} now; up to {max} (the speed drops while idle)";
    }
}

/// <summary>The real one (guarded): the configuration manager and the display class key. Read only.</summary>
public sealed unsafe partial class CfgMgrGpuAdapters : IGpuAdapters
{
    private const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\";
    private const string DisplayClass = "{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const uint FilterPresentClass = 0x100 | 0x200;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid set, uint id)
    {
        public Guid Set = set;
        public uint Id = id;
    }

    private static readonly Guid Device = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly Guid Pci = new("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");

    public CfgMgrGpuAdapters() => SystemGuard.Check("The display adapters");

    public IReadOnlyList<GpuAdapter> All()
    {
        var list = new List<GpuAdapter>();
        if (CM_Get_Device_ID_List_SizeW(out var size, DisplayClass, FilterPresentClass) != 0 || size < 2) return list;
        var buffer = new char[size];
        fixed (char* b = buffer)
            if (CM_Get_Device_ID_ListW(DisplayClass, b, size, FilterPresentClass) != 0) return list;
        foreach (var id in new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if (CM_Locate_DevNodeW(out var node, id, 0) != 0 || Text(node, new(Device, 11)) is not { Length: > 0 } driver) continue;
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(ClassKey + driver, writable: false);
            list.Add(new GpuAdapter(id, key?.GetValue("DriverDesc") as string, key?.GetValue("DriverVersion") as string, key?.GetValue("DriverDate") as string,
                key?.GetValue("HardwareInformation.qwMemorySize") ?? key?.GetValue("HardwareInformation.MemorySize"),
                Number(node, new(Device, 23)), Number(node, new(Pci, 9)), Number(node, new(Pci, 10)), Number(node, new(Pci, 11)), Number(node, new(Pci, 12))));
        }
        return list;
    }

    private static string Text(uint node, PropertyKey key)
    {
        uint size = 0;
        _ = CM_Get_DevNode_PropertyW(node, &key, out _, null, &size, 0);
        if (size < 2) return "";
        var buffer = new char[size / 2];
        fixed (char* b = buffer)
            return CM_Get_DevNode_PropertyW(node, &key, out var type, b, &size, 0) == 0 && type == 0x12 ? new string(buffer).TrimEnd('\0').Trim() : "";
    }

    // DEVPROP_TYPE_UINT32
    private static uint? Number(uint node, PropertyKey key)
    {
        uint value = 0, size = 4;
        return CM_Get_DevNode_PropertyW(node, &key, out var type, &value, &size, 0) == 0 && type == 7 ? value : null;
    }

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_ID_List_SizeW(out uint length, string? filter, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_ID_ListW(string? filter, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Locate_DevNodeW(out uint node, string id, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Get_DevNode_PropertyW(uint node, PropertyKey* key, out uint type, void* buffer, uint* size, uint flags);
}
