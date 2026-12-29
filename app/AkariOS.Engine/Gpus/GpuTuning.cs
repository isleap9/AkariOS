using System.Globalization;

namespace AkariOS.Core.Gpus;

/// <summary>A card's live numbers; null where the driver says nothing.</summary>
public sealed record GpuReading(int? CoreMhz, int? MemoryMhz, int? Temperature, double? Watts, int? Fan, int? Load, long? UsedMb, long? TotalMb, ulong Reasons)
{
    /// <summary>What holds the clocks back now (NVML's event reasons), or "".</summary>
    public string Limit => string.Join(", ", new[]
    {
        (0x4ul, "power limit"), (0x20ul | 0x40ul, "temperature"), (0x80ul, "power supply brake"),
    }.Where(r => (Reasons & r.Item1) != 0).Select(r => r.Item2));
}

public sealed record GpuRange(int Min, int Max)
{
    public bool Has(int v) => v >= Min && v <= Max;
    public int Clamp(int v) => Math.Clamp(v, Min, Max);
}

/// <summary>What the driver lets be set on a card; null = not on this card. Power's default is in watts; Fan = the fans'
/// speed in percent the driver takes.</summary>
public sealed record GpuLimits(GpuRange? Power, int PowerDefault, GpuRange? Clock, GpuRange? Core, GpuRange? Memory)
{
    public GpuRange? Fan { get; init; }

    // fans never slower than this from AkariOS, whatever the driver allows
    public const int SafeFanMin = 30;

    // the drivers of recent cards take offsets no card runs at (an RTX 5070: +1000 / +6000 MHz): the page stays below
    public static readonly GpuRange SafeCore = new(-300, 300);
    public static readonly GpuRange SafeMemory = new(-500, 1500);

    /// <summary>The driver's limits, the offsets kept within what the page offers.</summary>
    public GpuLimits Safe() => this with { Core = Cut(Core, SafeCore), Memory = Cut(Memory, SafeMemory), Fan = Cut(Fan, new(SafeFanMin, 100)) };

    private static GpuRange? Cut(GpuRange? driver, GpuRange safe) =>
        driver is null || Math.Max(driver.Min, safe.Min) is var min && Math.Min(driver.Max, safe.Max) is var max && min >= max ? null : new(min, max);

    public bool Any => Power is not null || Clock is not null || Core is not null || Memory is not null || Fan is not null;

    /// <summary>The driver's own settings.</summary>
    public GpuTuning Defaults => new(Power is null ? null : PowerDefault, null, Core is null ? null : 0, Memory is null ? null : 0);
}

/// <summary>A card's settings: the power limit (watts), the highest clock (null = none set), the clocks' offsets (MHz);
/// null = this card has no such setting. Fan = every fan at this speed in percent; null = the driver decides.</summary>
public sealed record GpuTuning(int? Power, int? MaxClock, int? Core, int? Memory)
{
    public int? Fan { get; init; }

    /// <summary>It runs the card beyond its own clocks (asked before it is tried).</summary>
    public bool Overclocks => Core > 0 || Memory > 0;

    /// <summary>What it sets, one per line, against the driver's own.</summary>
    public string Text(GpuTuning defaults)
    {
        static string Mhz(int v) => v.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " MHz";
        var lines = new List<string>();
        if (Power is { } p && p != defaults.Power) lines.Add($"Power limit {p} W");
        if (MaxClock is { } c) lines.Add($"Core clock at most {c} MHz");
        if (Core is { } core and not 0) lines.Add($"Core {Mhz(core)}");
        if (Memory is { } mem and not 0) lines.Add($"Memory {Mhz(mem)}");
        if (Fan is { } fan) lines.Add($"Fans at {fan} %");
        return lines.Count > 0 ? string.Join(", ", lines) : "The driver's own settings";
    }
}

/// <summary>A card through the NVIDIA driver (NVML). Reads never change anything; each setter throws when the driver
/// refuses. The settings are the driver's own until the next restart: nothing is written to disk or the card.</summary>
public interface INvmlCard
{
    uint Bus { get; }
    GpuReading Read();
    GpuLimits Limits();

    /// <summary>The power limit and the offsets in force (the highest clock can't be read back: null).</summary>
    GpuTuning Current();

    void SetPower(int watts);
    void SetMaxClock(int min, int max);
    void ClearMaxClock();
    void SetCoreOffset(int mhz);
    void SetMemoryOffset(int mhz);

    /// <summary>Every fan at this speed (percent), until ClearFan or a restart.</summary>
    void SetFan(int percent);

    /// <summary>The driver decides the fans' speed again.</summary>
    void ClearFan();
}

/// <summary>NVML: the NVIDIA cards (none without the driver).</summary>
public interface INvml
{
    IReadOnlyList<INvmlCard> Cards();

    /// <summary>The driver was restarted: everything read again from it.</summary>
    void Reset();
}

/// <summary>
/// Changes a card's settings (native only): all of them or none. A setting the driver refuses puts the others back as
/// they were. Which highest clock is set is what this object last set, as the driver can't say.
/// </summary>
public sealed class GpuTuner(INvmlCard card)
{
    private int? _maxClock;

    public GpuLimits Limits { get; } = card.Limits().Safe();

    /// <summary>A fan curve runs the fans: settings leave them alone and say nothing of them.</summary>
    public bool FansElsewhere { get; set; }

    public GpuTuning Current() => card.Current() with { MaxClock = _maxClock, Fan = FansElsewhere ? null : card.Current().Fan };

    /// <summary>Why these can't be set, or "".</summary>
    public string Check(GpuTuning t)
    {
        static string Bad(string what, int? v, GpuRange? r, string unit) => v is null ? "" : r is null ? $"{what}: not on this card" : r.Has(v.Value) ? "" : $"{what}: {r.Min} to {r.Max} {unit}";
        return new[]
        {
            Bad("Power limit", t.Power, Limits.Power, "W"), Bad("Highest clock", t.MaxClock, Limits.Clock, "MHz"),
            Bad("Core offset", t.Core, Limits.Core, "MHz"), Bad("Memory offset", t.Memory, Limits.Memory, "MHz"),
            Bad("Fan speed", t.Fan, Limits.Fan, "%"),
        }.FirstOrDefault(b => b.Length > 0) ?? "";
    }

    /// <summary>Sets them all; on a refusal the earlier ones are back and it throws.</summary>
    public void Set(GpuTuning t)
    {
        if (Check(t) is { Length: > 0 } bad) throw new ArgumentException(bad, nameof(t));
        var before = Current();
        try { Write(t); }
        catch (Exception e)
        {
            try { Write(before); }
            catch (Exception b) { throw new InvalidOperationException($"{e.Message}; the earlier settings could not all be put back ({b.Message}): restart the PC to clear them", e); }
            throw;
        }
    }

    public void Reset() => Set(Limits.Defaults);

    /// <summary>Set, then read back: a value the driver took but changed is a failure too.</summary>
    public void SetChecked(GpuTuning t)
    {
        var before = Current();
        Set(t);
        var now = Current();
        if (now == t) return;
        Set(before);
        throw new InvalidOperationException($"the driver set something else ({now.Text(Limits.Defaults)}); the earlier settings are back");
    }

    // the fans first, then the power limit and the highest clock before the offsets, which raise the clocks; fans the
    // driver runs are left alone
    private void Write(GpuTuning t)
    {
        if (FansElsewhere) { }
        else if (t.Fan is { } fan) card.SetFan(fan);
        else if (Limits.Fan is not null && card.Current().Fan is not null) card.ClearFan();
        if (t.Power is { } p) card.SetPower(p);
        if (t.MaxClock is { } c)
        {
            card.SetMaxClock(Limits.Clock!.Min, c);
            _maxClock = c;
        }
        else if (Limits.Clock is not null)
        {
            card.ClearMaxClock();
            _maxClock = null;
        }
        if (t.Core is { } core) card.SetCoreOffset(core);
        if (t.Memory is { } mem) card.SetMemoryOffset(mem);
    }
}

/// <summary>A file that exists only while new settings are tried: still there at the next start, the try didn't end
/// (AkariOS or the PC stopped). Written to the disk before the first setting changes.</summary>
public sealed class GpuTryMarker(string path)
{
    public string Path => path;

    public bool Left { get; } = File.Exists(path);

    public void Begin(string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        using var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        f.Write(System.Text.Encoding.UTF8.GetBytes(text));
        f.Flush(flushToDisk: true);
    }

    public void End()
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
