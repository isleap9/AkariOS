using System.ComponentModel;
using System.Runtime.InteropServices;
using AkariOS.Core.Apps;

namespace AkariOS.Core.Machine;

/// <summary>A device Windows knows: its instance id, name, class, whether it is connected now, its driver's .inf (oem12.inf).</summary>
public sealed record DeviceInfo(string InstanceId, string Name, string ClassName, bool Present, string Inf);

/// <summary>Every device, connected or not (configuration manager). Read only.</summary>
public interface IDevices
{
    IReadOnlyList<DeviceInfo> All();
}

/// <summary>A driver package with the connected devices that use it.</summary>
public sealed record DriverEntry(DriverPackage Package, IReadOnlyList<string> Devices)
{
    public string Name => Devices.Count > 0 ? Devices[0] : Path.GetFileName(Package.OriginalFileName);

    /// <summary>Classes a PC can't do without while it runs: deleting one says so.</summary>
    public bool IsCritical => Package.ClassName is "Display" or "Net" or "SCSIAdapter" or "HDC" or "System" or "DiskDrive" or "USB";
}

/// <summary>The Drivers and Devices lists' rules (native only, after Akari Dash). Pure.</summary>
public static class DeviceLists
{
    // not plugged-in hardware: software devices, root-enumerated and firmware-less ones, shadow copies
    private static readonly string[] NotHardware = [@"SWD\", @"ROOT\", @"HTREE\", @"STORAGE\VOLUMESNAPSHOT"];

    /// <summary>Devices Windows remembers that aren't connected (Device Manager's hidden ones), hardware only.</summary>
    public static IReadOnlyList<DeviceInfo> Ghosts(IEnumerable<DeviceInfo> all) =>
        [.. all.Where(d => !d.Present && !NotHardware.Any(p => d.InstanceId.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(d => d.ClassName, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>The driver packages, named after the connected devices that use them.</summary>
    public static IReadOnlyList<DriverEntry> Drivers(IEnumerable<DriverPackage> packages, IEnumerable<DeviceInfo> devices)
    {
        var byInf = devices.Where(d => d.Present && d.Inf.Length > 0).ToLookup(d => d.Inf, d => d.Name, StringComparer.OrdinalIgnoreCase);
        return [.. packages.Select(p => new DriverEntry(p, [.. byInf[p.Driver].Distinct()]))
            .OrderBy(d => d.Package.ClassName, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>pnputil's exit codes that mean it worked (3010: a restart finishes it).</summary>
    public static bool Worked(int code) => code is 0 or 3010;

    /// <summary>Why pnputil refused: its last line, else its code.</summary>
    public static string Reason(ExeResult r) =>
        r.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() is { Length: > 0 } line ? line : $"pnputil ended with code {r.ExitCode}";
}

/// <summary>The real one (guarded): cfgmgr32.</summary>
public sealed unsafe partial class CfgMgrDevices : IDevices
{
    private const uint Phantom = 1;
    private const int Ok = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid set, uint id)
    {
        public Guid Set = set;
        public uint Id = id;
    }

    private static readonly Guid DeviceSet = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly PropertyKey FriendlyName = new(DeviceSet, 14);
    private static readonly PropertyKey Description = new(DeviceSet, 2);
    private static readonly PropertyKey Class = new(DeviceSet, 9);
    private static readonly PropertyKey InfPath = new(new("a8b865dd-2e3d-4094-ad97-e593a70c75d6"), 5);

    public CfgMgrDevices() => SystemGuard.Check("Devices");

    public IReadOnlyList<DeviceInfo> All()
    {
        var list = new List<DeviceInfo>();
        foreach (var id in Ids())
        {
            var present = CM_Locate_DevNodeW(out var node, id, 0) == Ok;
            if (!present && CM_Locate_DevNodeW(out node, id, Phantom) != Ok) continue;
            var name = Text(node, FriendlyName) is { Length: > 0 } f ? f : Text(node, Description);
            list.Add(new DeviceInfo(id, name.Length > 0 ? name : id, Text(node, Class) is { Length: > 0 } c ? c : "Other", present, Text(node, InfPath)));
        }
        return list;
    }

    // the list may grow between the size and the read: tried again
    private static string[] Ids()
    {
        for (var i = 0; i < 5; i++)
        {
            Check(CM_Get_Device_ID_List_SizeW(out var size, null, 0));
            var buffer = new char[size];
            int r;
            fixed (char* b = buffer) r = CM_Get_Device_ID_ListW(null, b, size, 0);
            if (r == Ok) return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (r != 0x1A) Check(r);   // CR_BUFFER_SMALL
        }
        throw new InvalidOperationException("the list of devices keeps changing");
    }

    private static string Text(uint node, PropertyKey key)
    {
        uint size = 0;
        _ = CM_Get_DevNode_PropertyW(node, &key, out _, null, &size, 0);
        if (size < 2) return "";
        var buffer = new char[size / 2];
        fixed (char* b = buffer)
            // DEVPROP_TYPE_STRING
            return CM_Get_DevNode_PropertyW(node, &key, out var type, b, &size, 0) == Ok && type == 0x12 ? new string(buffer).TrimEnd('\0').Trim() : "";
    }

    private static void Check(int r)
    {
        if (r != Ok) throw new InvalidOperationException($"Windows' list of devices can't be read (0x{r:X})");
    }

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_ID_List_SizeW(out uint length, string? filter, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Get_Device_ID_ListW(string? filter, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CM_Locate_DevNodeW(out uint node, string id, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial int CM_Get_DevNode_PropertyW(uint node, PropertyKey* key, out uint type, char* buffer, uint* size, uint flags);
}
