using AkariOS.Core.Gpus;

namespace AkariOS.Core.Tests;

/// <summary>A card without a driver: what was set on it, in order; a setting in Refuse fails, one in Bend is changed.</summary>
public sealed class FakeNvmlCard : INvmlCard
{
    public uint Bus => 7;
    public List<string> Calls { get; } = [];
    public HashSet<string> Refuse { get; } = [];
    public HashSet<string> Once { get; } = [];
    public bool Bend { get; set; }
    public GpuLimits Driver { get; set; } = new(new(175, 250), 250, new(180, 3090), new(-1000, 1000), new(-2000, 6000)) { Fan = new(0, 100) };
    public int Power { get; set; } = 250;
    public int? Max { get; private set; }
    public int Core { get; set; }
    public int Memory { get; set; }
    public int? Fan { get; set; }
    public GpuReading Reading { get; set; } = new(2670, 14001, 39, 36.2, 0, 8, 2347, 12227, 0);
    public bool Dead { get; set; }

    private void Set(string what, int value, Action write)
    {
        Calls.Add($"{what} {value}");
        if (Once.Remove(what) || Refuse.Contains(what)) throw new InvalidOperationException($"{what} refused");
        write();
    }

    public GpuReading Read() => Dead ? throw new InvalidOperationException("the card doesn't answer") : Reading;
    public GpuLimits Limits() => Driver;
    public GpuTuning Current() => new(Driver.Power is null ? null : Power, null, Driver.Core is null ? null : Core, Driver.Memory is null ? null : Memory) { Fan = Fan };
    public void SetPower(int watts) => Set("power", watts, () => Power = Bend ? watts + 1 : watts);
    public void SetMaxClock(int min, int max) => Set("max", max, () => Max = max);
    public void ClearMaxClock() => Set("max", 0, () => Max = null);
    public void SetCoreOffset(int mhz) => Set("core", mhz, () => Core = mhz);
    public void SetMemoryOffset(int mhz) => Set("memory", mhz, () => Memory = mhz);
    public void SetFan(int percent) => Set("fan", percent, () => Fan = percent);
    public void ClearFan() => Set("fan", 0, () => Fan = null);
}

public sealed class FakeNvml(params INvmlCard[] cards) : INvml
{
    public int Resets { get; private set; }
    public IReadOnlyList<INvmlCard> Cards() => cards;
    public void Reset() => Resets++;
}
