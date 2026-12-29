using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>src/Tweaks/Customize/Region/ListSeparator.ps1: list separator Choice, Default = this region's own.</summary>
[TweakCode("region-list-separator")]
public sealed class ListSeparator : ITweakCode
{
    private static readonly string[] Known = [",", ";"];

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var now = RegionFormat.Value(c.Registry, "sList");
        if (now == RegionFormat.Default(c.Registry, "sList")) return "Default";
        return Array.IndexOf(Known, now) >= 0 ? now : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sList", value as string ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "sList", "Default");
}
