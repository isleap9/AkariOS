using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>src/Tweaks/Customize/Region/Decimal.ps1: decimal symbol Choice, Default = this region's own.</summary>
[TweakCode("region-decimal")]
public sealed class Decimal : ITweakCode
{
    private static readonly string[] Known = [".", ","];

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var now = RegionFormat.Value(c.Registry, "sDecimal");
        if (now == RegionFormat.Default(c.Registry, "sDecimal")) return "Default";
        return Array.IndexOf(Known, now) >= 0 ? now : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sDecimal", value as string ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sDecimal", "Default");
}
