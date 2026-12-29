namespace AkariOS.Core.Gpus;

/// <summary>
/// The fan curves' process (AkariOS-Native.exe --gpu-fans, no window; one at a time: the caller holds a named mutex):
/// reads gpu-profiles.json's curves, runs them every <see cref="GpuFanLoop.Every"/>, reads the file again when it
/// changed, and ends with every fan back to the driver once no curve is left (or <see cref="Run"/>'s token is cancelled).
/// </summary>
public sealed class GpuFanHost(GpuProfileStore store, Func<IReadOnlyList<(GpuCard Card, INvmlCard? Nvml)>> cards, IAkariLog log)
{
    public const string Argument = "--gpu-fans";
    public const string MutexName = @"Global\AkariOS.Native.GpuFans";

    private readonly GpuFanLoop _loop = new(log);
    private DateTime _read = DateTime.MinValue;

    public GpuFanLoop Loop => _loop;

    /// <summary>The curves again from the file when it changed; false = nothing left to run.</summary>
    public bool Refresh()
    {
        var at = File.Exists(store.Path) ? File.GetLastWriteTimeUtc(store.Path) : DateTime.MinValue;
        if (at != _read || _read == DateTime.MinValue)
        {
            _read = at;
            store.Load();
            var wanted = store.Curves.Select(c => (Card: c.Key, Curve: new GpuFanCurve(c.Value))).Where(c => c.Curve.Valid).ToList();
            var pairs = wanted.Count == 0 ? [] : cards();
            _loop.Use([.. wanted.Select(w => pairs.FirstOrDefault(p => string.Equals(p.Card.InstanceId, w.Card, StringComparison.OrdinalIgnoreCase)) is { Nvml: { } n } ? (n, w.Curve) : default)
                .Where(x => x.Item1 is not null)]);
        }
        return _loop.Buses.Count > 0;
    }

    /// <summary>Runs until no curve is left or the token is cancelled; the fans are the driver's again after.</summary>
    public void Run(CancellationToken stop, Action<TimeSpan>? wait = null)
    {
        wait ??= t => stop.WaitHandle.WaitOne(t);
        try
        {
            if (Refresh()) log.Write($"Applied: fan curve for {_loop.Buses.Count} graphics card(s)");
            while (!stop.IsCancellationRequested && Refresh())
            {
                _loop.Step();
                wait(GpuFanLoop.Every);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            log.Write($"Failed: fan curve: {e.Message}; the fans are the driver's again");
        }
        finally { _loop.Stop(); }
    }
}
