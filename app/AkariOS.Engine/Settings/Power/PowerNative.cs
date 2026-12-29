using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

public sealed record InstalledPowerPlan(Guid Guid, string Name, string? Description);

/// <summary>Raw power-management calls. Implemented live via powrprof.dll and faked in tests.</summary>
public interface IPowerNative
{
    Guid? GetActiveScheme();

    bool SetActiveScheme(Guid scheme);

    bool WriteValueIndex(Guid scheme, Guid subgroup, Guid setting, PowerContext context, int value);

    int? ReadValueIndex(Guid scheme, Guid subgroup, Guid setting, PowerContext context);

    IReadOnlyList<InstalledPowerPlan> ReadInstalledPlans();

    bool DuplicateScheme(Guid source, Guid? desiredGuid, out Guid created);

    bool DeleteScheme(Guid scheme);

    bool RestoreDefaultSchemes();

    bool WriteFriendlyName(Guid scheme, string name);

    bool WriteDescription(Guid scheme, string description);

    bool ImportScheme(string filePath);
}

/// <summary>Live powrprof.dll power scheme access. Guarded against use under test.</summary>
public sealed class LivePowerNative : IPowerNative
{
    private const uint ErrorSuccess = 0;
    private const uint ErrorMoreData = 234;
    private const uint AccessScheme = 16;

    private readonly IAkariLogService _log;

    public LivePowerNative(IAkariLogService log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("access live power schemes");
    }

    public Guid? GetActiveScheme()
    {
        if (PowerGetActiveScheme(IntPtr.Zero, out var buffer) != ErrorSuccess || buffer == IntPtr.Zero)
        {
            _log.Warning($"PowerGetActiveScheme failed (error {Marshal.GetLastWin32Error()}).");
            return null;
        }

        try
        {
            return Marshal.PtrToStructure<Guid>(buffer);
        }
        finally
        {
            LocalFree(buffer);
        }
    }

    public bool SetActiveScheme(Guid scheme)
    {
        var rc = PowerSetActiveScheme(IntPtr.Zero, ref scheme);
        if (rc != ErrorSuccess)
        {
            _log.Warning($"PowerSetActiveScheme failed with code {rc}.");
        }

        return rc == ErrorSuccess;
    }

    public bool WriteValueIndex(Guid scheme, Guid subgroup, Guid setting, PowerContext context, int value)
    {
        var rc = context == PowerContext.DC
            ? PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, unchecked((uint)value))
            : PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, unchecked((uint)value));
        if (rc != ErrorSuccess)
        {
            _log.Warning($"PowerWrite{(context == PowerContext.DC ? "DC" : "AC")}ValueIndex failed for {setting} with code {rc}.");
        }

        return rc == ErrorSuccess;
    }

    public int? ReadValueIndex(Guid scheme, Guid subgroup, Guid setting, PowerContext context)
    {
        uint value;
        var rc = context == PowerContext.DC
            ? PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out value)
            : PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref subgroup, ref setting, out value);
        return rc == ErrorSuccess ? unchecked((int)value) : null;
    }

    public IReadOnlyList<InstalledPowerPlan> ReadInstalledPlans()
    {
        var plans = new List<InstalledPowerPlan>();
        for (uint index = 0; ; index++)
        {
            var size = 16u;
            var rc = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, index, out var guid, ref size);
            if (rc != ErrorSuccess)
            {
                break;
            }

            var name = ReadSchemeString(guid, friendly: true) ?? guid.ToString("D");
            var description = ReadSchemeString(guid, friendly: false);
            plans.Add(new InstalledPowerPlan(guid, name, description));
        }

        return plans;
    }

    public bool DuplicateScheme(Guid source, Guid? desiredGuid, out Guid created)
    {
        created = Guid.Empty;
        var desiredPointer = IntPtr.Zero;
        if (desiredGuid is { } desired)
        {
            desiredPointer = Marshal.AllocHGlobal(16);
            Marshal.StructureToPtr(desired, desiredPointer, false);
        }

        var destination = desiredPointer;
        try
        {
            var rc = PowerDuplicateScheme(IntPtr.Zero, ref source, ref destination);
            if (rc == ErrorSuccess && destination != IntPtr.Zero)
            {
                created = Marshal.PtrToStructure<Guid>(destination);
            }

            if (destination != IntPtr.Zero && destination != desiredPointer)
            {
                LocalFree(destination);
            }

            return rc == ErrorSuccess && created != Guid.Empty;
        }
        finally
        {
            if (desiredPointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(desiredPointer);
            }
        }
    }

    public bool DeleteScheme(Guid scheme) => PowerDeleteScheme(IntPtr.Zero, ref scheme) == ErrorSuccess;

    public bool RestoreDefaultSchemes() => PowerRestoreDefaultPowerSchemes() == ErrorSuccess;

    public bool WriteFriendlyName(Guid scheme, string name) => WriteSchemeString(scheme, name, friendly: true);

    public bool WriteDescription(Guid scheme, string description) => WriteSchemeString(scheme, description, friendly: false);

    public bool ImportScheme(string filePath)
    {
        var imported = IntPtr.Zero;
        try
        {
            var rc = PowerImportPowerScheme(IntPtr.Zero, filePath, ref imported);
            if (rc != ErrorSuccess)
            {
                _log.Warning($"PowerImportPowerScheme failed for '{filePath}' with code {rc}.");
                return false;
            }

            return true;
        }
        finally
        {
            if (imported != IntPtr.Zero)
            {
                LocalFree(imported);
            }
        }
    }

    private string? ReadSchemeString(Guid scheme, bool friendly)
    {
        var size = 0u;
        var rc = friendly
            ? PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size)
            : PowerReadDescription(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);

        if (size == 0 || (rc != ErrorSuccess && rc != ErrorMoreData))
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var bufferSize = size;
            rc = friendly
                ? PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref bufferSize)
                : PowerReadDescription(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref bufferSize);
            if (rc != ErrorSuccess)
            {
                return null;
            }

            var characters = (int)Math.Min(bufferSize, size) / 2;
            var text = Marshal.PtrToStringUni(buffer, characters)?.TrimEnd('\0');
            return string.IsNullOrEmpty(text) ? null : text;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private bool WriteSchemeString(Guid scheme, string text, bool friendly)
    {
        var bytes = Encoding.Unicode.GetBytes(text + "\0");
        var rc = friendly
            ? PowerWriteFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, bytes, (uint)bytes.Length)
            : PowerWriteDescription(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, bytes, (uint)bytes.Length);
        return rc == ErrorSuccess;
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, out uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDCValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, out uint valueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerEnumerate(IntPtr rootPowerKey, IntPtr schemeGuid, IntPtr subGroupOfPowerSettingsGuid, uint accessFlags, uint index, out Guid buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid, IntPtr powerSettingGuid, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadDescription(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid, IntPtr powerSettingGuid, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteFriendlyName(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid, IntPtr powerSettingGuid, byte[] buffer, uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteDescription(IntPtr rootPowerKey, ref Guid schemeGuid, IntPtr subGroupOfPowerSettingsGuid, IntPtr powerSettingGuid, byte[] buffer, uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerDuplicateScheme(IntPtr rootPowerKey, ref Guid sourceSchemeGuid, ref IntPtr destinationSchemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerDeleteScheme(IntPtr rootPowerKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerRestoreDefaultPowerSchemes();

    [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
    private static extern uint PowerImportPowerScheme(IntPtr rootPowerKey, string importFileNamePath, ref IntPtr importedSchemeGuid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}


/// <summary>Live battery probe using GetSystemPowerStatus. Guarded against use under test.</summary>
public sealed class WindowsHardwareProbe : IHardwareProbe
{
    private const byte BatteryFlagNoBattery = 128;
    private const byte BatteryFlagUnknown = 255;
    private readonly Lazy<bool?> _hasBattery;

    public WindowsHardwareProbe()
    {
        LiveSystemGuard.ThrowIfUnderTest("query battery hardware");
        _hasBattery = new Lazy<bool?>(Query, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool? HasBattery() => _hasBattery.Value;

    private static bool? Query()
    {
        if (!GetSystemPowerStatus(out var status))
        {
            return null;
        }

        if (status.BatteryFlag == BatteryFlagUnknown)
        {
            return null;
        }

        return (status.BatteryFlag & BatteryFlagNoBattery) == 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
}
