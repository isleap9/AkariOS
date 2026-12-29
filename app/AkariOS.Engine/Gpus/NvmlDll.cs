using System.Runtime.InteropServices;
using System.Text;

namespace AkariOS.Core.Gpus;

/// <summary>
/// The real one (guarded): nvml.dll, which the NVIDIA driver puts in System32 (only that one is loaded). Documented NVML
/// calls only; layouts checked against driver 617.42 (getters). A card is kept by its PCI bus id and its handle asked for
/// at each call, so a driver restarted meanwhile never leaves a stale one.
/// </summary>
public sealed unsafe partial class NvmlDll : INvml
{
    private static readonly Lock Gate = new();
    private static bool _ready;

    public NvmlDll() => SystemGuard.Check("The NVIDIA driver");

    private const int Graphics = 0, MemoryClock = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct PciInfo
    {
        public fixed byte Legacy[16];
        public uint Domain, Bus, Device, DeviceId, SubSystemId;
        public fixed byte BusId[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Offset
    {
        public uint Version;
        public int Type, PState, Mhz, Min, Max;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryInfo
    {
        public ulong Total, Free, Used;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Utilization
    {
        public uint Gpu, Memory;
    }

    // false: no NVIDIA driver (or one too old)
    private static bool Ready()
    {
        if (_ready) return true;
        try { return _ready = nvmlInit_v2() == 0; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { return false; }
    }

    public IReadOnlyList<INvmlCard> Cards()
    {
        lock (Gate)
        {
            var list = new List<INvmlCard>();
            if (!Ready() || nvmlDeviceGetCount_v2(out var count) != 0) return list;
            for (uint i = 0; i < count; i++)
            {
                PciInfo pci;
                if (nvmlDeviceGetHandleByIndex_v2(i, out var h) != 0 || nvmlDeviceGetPciInfo_v3(h, &pci) != 0) continue;
                list.Add(new Card(pci.Bus, Encoding.ASCII.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(pci.BusId))));
            }
            return list;
        }
    }

    public void Reset()
    {
        lock (Gate)
        {
            if (_ready) _ = nvmlShutdown();
            _ready = false;
        }
    }

    private sealed class Card(uint bus, string busId) : INvmlCard
    {
        public uint Bus => bus;

        private T With<T>(Func<IntPtr, T> read)
        {
            lock (Gate)
            {
                if (!Ready()) throw new InvalidOperationException("the NVIDIA driver isn't running");
                Check(nvmlDeviceGetHandleByPciBusId_v2(busId, out var h), "the card can't be found");
                return read(h);
            }
        }

        private void Do(string what, Func<IntPtr, int> call) => With(h =>
        {
            Check(Try(() => call(h)), what);
            return true;
        });

        // a function this driver doesn't have = NVML_ERROR_FUNCTION_NOT_FOUND
        private static int Try(Func<int> call)
        {
            try { return call(); }
            catch (EntryPointNotFoundException) { return 13; }
        }

        private static void Check(int code, string what)
        {
            if (code != 0) throw new InvalidOperationException($"{what}: {Reason(code)}");
        }

        private static string Reason(int code) => code switch
        {
            3 or 13 => "not supported by this card or driver",
            4 => "AkariOS needs to run as administrator",
            2 => "the driver refuses this value",
            15 => "the card doesn't answer",
            _ => $"the driver says no (NVML error {code})",
        };

        private delegate int Getter(IntPtr h, out uint value);

        private static int? Number(IntPtr h, Getter get)
        {
            uint v = 0;
            return Try(() => get(h, out v)) == 0 ? (int)v : null;
        }

        public GpuReading Read() => With(h =>
        {
            ulong reasons = 0;
            if (Try(() => nvmlDeviceGetCurrentClocksEventReasons(h, out reasons)) != 0) reasons = 0;
            Utilization u = default;
            MemoryInfo m = default;
            var load = Try(() => nvmlDeviceGetUtilizationRates(h, out u)) == 0;
            var memory = Try(() => nvmlDeviceGetMemoryInfo(h, out m)) == 0;
            return new GpuReading(Number(h, (IntPtr d, out uint v) => nvmlDeviceGetClockInfo(d, Graphics, out v)),
                Number(h, (IntPtr d, out uint v) => nvmlDeviceGetClockInfo(d, MemoryClock, out v)),
                Number(h, (IntPtr d, out uint v) => nvmlDeviceGetTemperature(d, 0, out v)),
                Number(h, nvmlDeviceGetPowerUsage) is { } mw ? mw / 1000.0 : null, Number(h, nvmlDeviceGetFanSpeed), load ? (int)u.Gpu : null,
                memory ? (long)(m.Used >> 20) : null, memory ? (long)(m.Total >> 20) : null, reasons);
        });

        private static Offset? ReadOffset(IntPtr h, int type)
        {
            var o = new Offset { Version = (uint)sizeof(Offset) | 1 << 24, Type = type };
            return Try(() => nvmlDeviceGetClockOffsets(h, ref o)) == 0 ? o : null;
        }

        public GpuLimits Limits() => With(h =>
        {
            uint min = 0, max = 0;
            var power = Try(() => nvmlDeviceGetPowerManagementLimitConstraints(h, out min, out max)) == 0 && max > min ? new GpuRange((int)Math.Ceiling(min / 1000.0), (int)(max / 1000)) : null;
            var standard = Number(h, nvmlDeviceGetPowerManagementDefaultLimit);
            if (standard is null || Number(h, nvmlDeviceGetPowerManagementLimit) is null) power = null;
            uint low = 0, high = 0;
            var clock = Try(() => nvmlDeviceGetMinMaxClockOfPState(h, Graphics, 0, out low, out high)) == 0 && high > low ? new GpuRange((int)low, (int)high) : null;
            static GpuRange? Range(Offset? o) => o is { } x && x.Max > x.Min ? new GpuRange(x.Min, x.Max) : null;
            uint fanMin = 0, fanMax = 0;
            var fan = Fans(h) > 0 && Try(() => nvmlDeviceGetMinMaxFanSpeed(h, out fanMin, out fanMax)) == 0 && fanMax > fanMin ? new GpuRange((int)fanMin, (int)fanMax) : null;
            return new GpuLimits(power, power is null ? 0 : power.Clamp(standard!.Value / 1000), clock, Range(ReadOffset(h, Graphics)), Range(ReadOffset(h, MemoryClock))) { Fan = fan };
        });

        private static uint Fans(IntPtr h)
        {
            uint n = 0;
            return Try(() => nvmlDeviceGetNumFans(h, out n)) == 0 ? n : 0;
        }

        // the first fan's set speed while it is the user's (policy 1 = manual), else null
        private static int? ManualFan(IntPtr h)
        {
            if (Fans(h) == 0) return null;
            uint policy = 0, target = 0;
            return Try(() => nvmlDeviceGetFanControlPolicy_v2(h, 0, out policy)) == 0 && policy == 1 && Try(() => nvmlDeviceGetTargetFanSpeed(h, 0, out target)) == 0 ? (int)target : null;
        }

        public GpuTuning Current() => With(h => new GpuTuning(Number(h, nvmlDeviceGetPowerManagementLimit) / 1000, null,
            ReadOffset(h, Graphics)?.Mhz, ReadOffset(h, MemoryClock)?.Mhz) { Fan = ManualFan(h) });

        public void SetFan(int percent) => Do("Fan speed", h =>
        {
            for (uint i = 0, n = Fans(h); i < n; i++)
                if (Try(() => nvmlDeviceSetFanSpeed_v2(h, i, (uint)percent)) is var code and not 0) return code;
            return 0;
        });

        public void ClearFan() => Do("Fan speed", h =>
        {
            for (uint i = 0, n = Fans(h); i < n; i++)
                if (Try(() => nvmlDeviceSetDefaultFanSpeed_v2(h, i)) is var code and not 0) return code;
            return 0;
        });

        public void SetPower(int watts) => Do("Power limit", h => nvmlDeviceSetPowerManagementLimit(h, (uint)watts * 1000));

        public void SetMaxClock(int min, int max) => Do("Highest clock", h => nvmlDeviceSetGpuLockedClocks(h, (uint)min, (uint)max));

        public void ClearMaxClock() => Do("Highest clock", nvmlDeviceResetGpuLockedClocks);

        public void SetCoreOffset(int mhz) => SetOffset("Core offset", Graphics, mhz);

        public void SetMemoryOffset(int mhz) => SetOffset("Memory offset", MemoryClock, mhz);

        private void SetOffset(string what, int type, int mhz) => Do(what, h =>
        {
            var o = new Offset { Version = (uint)sizeof(Offset) | 1 << 24, Type = type, Mhz = mhz };
            return nvmlDeviceSetClockOffsets(h, ref o);
        });
    }

    private const string Dll = "nvml.dll";

    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlInit_v2();
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlShutdown();
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetCount_v2(out uint count);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
    [LibraryImport(Dll, StringMarshalling = StringMarshalling.Utf8), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetHandleByPciBusId_v2(string busId, out IntPtr device);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetPciInfo_v3(IntPtr device, PciInfo* pci);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint value);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetClockInfo(IntPtr device, int type, out uint mhz);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetFanSpeed(IntPtr device, out uint percent);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization value);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetMemoryInfo(IntPtr device, out MemoryInfo value);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetCurrentClocksEventReasons(IntPtr device, out ulong reasons);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetPowerManagementLimit(IntPtr device, out uint milliwatts);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr device, out uint milliwatts);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr device, out uint min, out uint max);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetMinMaxClockOfPState(IntPtr device, int type, int pstate, out uint min, out uint max);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetClockOffsets(IntPtr device, ref Offset offset);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceSetClockOffsets(IntPtr device, ref Offset offset);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceSetPowerManagementLimit(IntPtr device, uint milliwatts);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceSetGpuLockedClocks(IntPtr device, uint min, uint max);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceResetGpuLockedClocks(IntPtr device);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetNumFans(IntPtr device, out uint count);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetMinMaxFanSpeed(IntPtr device, out uint min, out uint max);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetFanControlPolicy_v2(IntPtr device, uint fan, out uint policy);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceGetTargetFanSpeed(IntPtr device, uint fan, out uint percent);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceSetFanSpeed_v2(IntPtr device, uint fan, uint percent);
    [LibraryImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int nvmlDeviceSetDefaultFanSpeed_v2(IntPtr device, uint fan);
}
