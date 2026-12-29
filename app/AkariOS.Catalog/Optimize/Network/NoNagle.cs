using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Network;

/// <summary>src/Tweaks/Optimize/Network/NoNagle.ps1: turns Nagle and delayed ACKs off per interface (1/1). Revert removes
/// the values so Windows behaves as it ships.</summary>
[TweakCode("network-no-nagle")]
public sealed class NoNagle : ITweakCode
{
    private const string Root = @"HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";

    private static IEnumerable<string> Keys(RegistryEngine reg)
    {
        foreach (var name in reg.SubKeys(Root))
        {
            var p = $@"{Root}\{name}";
            var ip = reg.GetValue(p, "DhcpIPAddress");
            if (IsEmpty(ip)) ip = reg.GetValue(p, "IPAddress");
            if (!IsEmpty(ip)) yield return p;
        }
    }

    private static bool IsEmpty(object? v) => v is null || (v is string s && s.Length == 0) || (v is string[] a && a.Length == 0);

    private static bool IsOne(object? v) => v is not null && v switch
    {
        int n => n == 1,
        uint n => n == 1,
        long n => n == 1,
        byte n => n == 1,
        short n => n == 1,
        _ => string.Equals(v.ToString(), "1", StringComparison.Ordinal)
    };

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var keys = Keys(c.Registry).ToList();
        if (keys.Count == 0) return TweakState.Default;
        foreach (var p in keys)
        {
            if (!IsOne(c.Registry.GetValue(p, "TcpAckFrequency"))) return TweakState.Default;
            if (!IsOne(c.Registry.GetValue(p, "TCPNoDelay"))) return TweakState.Default;
        }
        return TweakState.Optimized;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var p in Keys(c.Registry))
        {
            c.Registry.SetValue(p, "TcpAckFrequency", 1, "DWord");
            c.Registry.SetValue(p, "TCPNoDelay", 1, "DWord");
        }
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var p in Keys(c.Registry))
        {
            c.Registry.RemoveValue(p, "TcpAckFrequency");
            c.Registry.RemoveValue(p, "TCPNoDelay");
        }
    }
}
