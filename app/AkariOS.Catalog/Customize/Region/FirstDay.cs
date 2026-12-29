using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>src/Tweaks/Customize/Region/FirstDay.ps1: first day of the week Choice, Default = this region's own.</summary>
[TweakCode("region-first-day")]
public sealed class FirstDay : ITweakCode
{
    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var now = RegionFormat.Value(c.Registry, "iFirstDayOfWeek");
        if (now == RegionFormat.Default(c.Registry, "iFirstDayOfWeek")) return "Default";
        return now switch { "0" => "Monday", "6" => "Sunday", _ => null };
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var v = (value as string) switch { "Monday" => "0", "Sunday" => "6", _ => "Default" };
        RegionFormat.Set(c.Registry, "iFirstDayOfWeek", v);
    }

    public void Revert(Tweak tweak, TweakContext c, object? value) => RegionFormat.Set(c.Registry, "iFirstDayOfWeek", "Default");
}
