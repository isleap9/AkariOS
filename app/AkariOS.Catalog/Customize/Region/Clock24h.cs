using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>src/Tweaks/Customize/Region/Clock24h.ps1: 24-hour clock (sShortTime/sTimeFormat/iTime), Default = this region's own.</summary>
[TweakCode("region-clock-24h")]
public sealed class Clock24h : ITweakCode
{
    public TweakState Detect(Tweak tweak, TweakContext c) =>
        RegionFormat.Value(c.Registry, "sShortTime") == "HH:mm" ? TweakState.Optimized : TweakState.Default;

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        RegionFormat.Set(c.Registry, "sShortTime", "HH:mm");
        RegionFormat.Set(c.Registry, "sTimeFormat", "HH:mm:ss");
        RegionFormat.Set(c.Registry, "iTime", "1");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var n in new[] { "sShortTime", "sTimeFormat", "iTime" }) RegionFormat.Set(c.Registry, n, "Default");
    }
}
