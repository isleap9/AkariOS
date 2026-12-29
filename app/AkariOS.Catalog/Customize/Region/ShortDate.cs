using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>src/Tweaks/Customize/Region/ShortDate.ps1: short date pattern Choice, Default = this region's own.</summary>
[TweakCode("region-short-date")]
public sealed class ShortDate : ITweakCode
{
    private static readonly string[] Known = ["yyyy-MM-dd", "dd/MM/yyyy", "M/d/yyyy"];

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var now = RegionFormat.Value(c.Registry, "sShortDate");
        if (now == RegionFormat.Default(c.Registry, "sShortDate")) return "Default";
        return Array.IndexOf(Known, now) >= 0 ? now : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sShortDate", value as string ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sShortDate", "Default");
}
