using System.Globalization;

namespace AkariOS.Core.Gpus;

/// <summary>
/// A fan curve: the fans' speed (percent) at each card temperature (°C), straight lines between the points, the first
/// point's speed below it and the last one's above it. Kept as text, "40:30,55:45,70:70,85:100", so two curves compare
/// by value. Never below <see cref="GpuLimits.SafeFanMin"/>.
/// </summary>
public sealed record GpuFanCurve(string Points)
{
    /// <summary>The temperatures the page's points are at.</summary>
    public static readonly int[] Temperatures = [40, 55, 70, 85];

    public static readonly GpuFanCurve Standard = Of([35, 50, 70, 100]);

    /// <summary>A curve over <see cref="Temperatures"/> with these speeds.</summary>
    public static GpuFanCurve Of(IReadOnlyList<int> speeds) =>
        new(string.Join(',', Temperatures.Zip(speeds, (t, s) => $"{t}:{Math.Clamp(s, GpuLimits.SafeFanMin, 100)}")));

    /// <summary>The points by temperature; null when the text isn't a curve (2 to 8 points, rising temperatures,
    /// speeds 30 to 100 that never fall).</summary>
    public IReadOnlyList<(int Temp, int Speed)>? Parse()
    {
        var list = new List<(int, int)>();
        foreach (var part in Points.Split(',', StringSplitOptions.TrimEntries))
        {
            var kv = part.Split(':');
            if (kv.Length != 2 || !int.TryParse(kv[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) ||
                !int.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)) return null;
            list.Add((t, s));
        }
        if (list.Count is < 2 or > 8) return null;
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Item2 is < GpuLimits.SafeFanMin or > 100 || list[i].Item1 is < 0 or > 110) return null;
            if (i > 0 && (list[i].Item1 <= list[i - 1].Item1 || list[i].Item2 < list[i - 1].Item2)) return null;
        }
        return list;
    }

    public bool Valid => Parse() is not null;

    /// <summary>The speed at this temperature.</summary>
    public int Speed(int temp)
    {
        var p = Parse() ?? throw new InvalidOperationException($"not a fan curve: {Points}");
        if (temp <= p[0].Temp) return p[0].Speed;
        for (var i = 1; i < p.Count; i++)
            if (temp <= p[i].Temp)
            {
                var (t0, s0) = p[i - 1];
                var (t1, s1) = p[i];
                return (int)Math.Round(s0 + (s1 - s0) * (temp - t0) / (double)(t1 - t0));
            }
        return p[^1].Speed;
    }

    public string Text => string.Join(", ", (Parse() ?? []).Select(p => $"{p.Speed} % at {p.Temp} °C"));
}

/// <summary>
/// Runs fan curves (AkariOS-Native.exe --gpu-fans): each <see cref="Step"/> reads each card's temperature and sets its
/// fans. Faster at once when it gets warmer; slower only once the card is <see cref="Hysteresis"/> °C below the
/// temperature that set the speed. A card whose temperature can't be read <see cref="MaxMisses"/> times in a row gets
/// its fans back to the driver and is left alone. <see cref="Stop"/> hands every fan it set back to the driver.
/// </summary>
public sealed class GpuFanLoop(IAkariLog log)
{
    public const int Hysteresis = 4;
    public const int MaxMisses = 3;
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(2);

    private sealed class Running(INvmlCard card, GpuFanCurve curve)
    {
        public INvmlCard Card => card;
        public GpuFanCurve Curve { get; set; } = curve;
        public int? Speed, At;
        public int Misses;
    }

    private readonly Dictionary<uint, Running> _cards = [];

    /// <summary>The cards it runs a curve for, by bus.</summary>
    public IReadOnlyCollection<uint> Buses => _cards.Keys;

    /// <summary>The curves to run now (by card); cards left out get their fans back.</summary>
    public void Use(IReadOnlyList<(INvmlCard Card, GpuFanCurve Curve)> curves)
    {
        foreach (var gone in _cards.Keys.Except(curves.Select(c => c.Card.Bus)).ToList())
        {
            Release(_cards[gone]);
            _cards.Remove(gone);
        }
        foreach (var (card, curve) in curves)
        {
            if (!curve.Valid) continue;
            if (_cards.TryGetValue(card.Bus, out var r))
            {
                if (r.Curve != curve) (r.Curve, r.Speed, r.At) = (curve, null, null);
            }
            else _cards[card.Bus] = new Running(card, curve);
        }
    }

    /// <summary>One reading and setting per card.</summary>
    public void Step()
    {
        foreach (var (bus, r) in _cards.ToList())
        {
            int? temp;
            try { temp = r.Card.Read().Temperature; }
            catch (InvalidOperationException) { temp = null; }
            if (temp is not { } t)
            {
                if (++r.Misses < MaxMisses) continue;
                log.Write($"Warning: fan curve: the temperature can't be read, the fans are the driver's again");
                Release(r);
                _cards.Remove(bus);
                continue;
            }
            r.Misses = 0;
            var want = r.Curve.Speed(t);
            if (r.Speed is { } now && (want == now || want < now && t > r.At - Hysteresis)) continue;
            try
            {
                r.Card.SetFan(want);
                (r.Speed, r.At) = (want, t);
            }
            catch (InvalidOperationException e)
            {
                log.Write($"Failed: fan curve: {e.Message}; the fans are the driver's again");
                Release(r);
                _cards.Remove(bus);
            }
        }
    }

    /// <summary>Every fan it set back to the driver.</summary>
    public void Stop()
    {
        foreach (var r in _cards.Values) Release(r);
        _cards.Clear();
    }

    private void Release(Running r)
    {
        try { r.Card.ClearFan(); }
        catch (InvalidOperationException e) { log.Write($"Failed: fan curve: the fans could not be handed back ({e.Message}); restart the PC to clear them"); }
    }
}
