using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Disable-Services without its Xbox and SharedAccess parts (4 = Disabled, 3 = Manual).</summary>
[TweakCode("lite-services")]
public sealed class LiteServices : ITweakCode
{
    public static readonly IReadOnlyList<(string Name, int Start)> Services =
    [
        ("DiagTrack", 4),
        ("dmwappushservice", 4),
        ("RetailDemo", 4),
        ("WMPNetworkSvc", 4),
        ("Fax", 4),
        ("CscService", 4),
        ("MapsBroker", 3),
        ("StorSvc", 3),
    ];

    public void Apply(Tweak tweak, TweakContext c, object? value) => Set(c, Services);

    /// <summary>Sets each service's startup type that exists on this PC; failures are logged, as the script warns.</summary>
    public static void Set(TweakContext c, IReadOnlyList<(string Name, int Start)> services)
    {
        foreach (var (name, start) in services)
        {
            if (!c.Registry.KeyExists($@"{ServiceStart.Root}\{name}")) continue;
            try { ServiceStart.Set(c.Registry, name, start == 4 ? "Disabled" : "Manual"); }
            catch (Exception e) { c.Log.Write($"Warning: service {name}: {e.Message}"); }
        }
    }
}
