using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog;

/// <summary>Registry rows a Tweak used to build with PowerShell code, now compiled into CatalogData.</summary>
public static class RowScript
{
    public static IReadOnlyList<RegistryRow> Rows(Tweak t, TweakContext c) => CatalogData.Rows(t.Id);
}
