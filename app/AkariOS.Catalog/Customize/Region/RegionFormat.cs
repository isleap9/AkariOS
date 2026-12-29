using System.Globalization;
using AkariOS.Core.Registry;

namespace AkariOS.Catalog.Customize.Region;

/// <summary>Helpers for Customize/Region (the C# of src/Tweaks/Customize/Region/Files/RegionFormat.ps1). The values
/// live in Control Panel\International; "Default" is this locale's own pattern, not a fixed country.</summary>
internal static class RegionFormat
{
    internal const string Key = @"HKCU:\Control Panel\International";

    internal static string? Locale(RegistryEngine reg) => reg.GetValue(Key, "LocaleName") as string;

    internal static CultureInfo? Culture(RegistryEngine reg)
    {
        var name = Locale(reg);
        if (string.IsNullOrEmpty(name)) return null;
        try { return new CultureInfo(name); } catch (CultureNotFoundException) { return null; }
    }

    internal static string Default(RegistryEngine reg, string name)
    {
        var c = Culture(reg);
        if (c is null) return "";
        return name switch
        {
            "sShortTime" => c.DateTimeFormat.ShortTimePattern,
            "sTimeFormat" => c.DateTimeFormat.LongTimePattern,
            "sShortDate" => c.DateTimeFormat.ShortDatePattern,
            "sDecimal" => c.NumberFormat.NumberDecimalSeparator,
            "sList" => c.TextInfo.ListSeparator,
            // .NET counts Sunday as 0; Windows' iFirstDayOfWeek counts Monday as 0 and Sunday as 6
            "iFirstDayOfWeek" => (((int)c.DateTimeFormat.FirstDayOfWeek + 6) % 7).ToString(CultureInfo.InvariantCulture),
            _ => ""
        };
    }

    internal static string Value(RegistryEngine reg, string name) => reg.GetValue(Key, name) as string ?? "";

    internal static void Set(RegistryEngine reg, string name, string value)
    {
        if (value == "Default") value = Default(reg, name);
        if (value.Length > 0) reg.SetValue(Key, name, value, "String");
        else reg.RemoveValue(Key, name);
    }
}
