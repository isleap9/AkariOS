using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>update-defer-policy: its Registry rows, compiled into CatalogData (the excluded list is joined with ';').</summary>
[TweakCode("update-defer-policy")]
public sealed class DeferUpdates : ITweakCode
{
    public IReadOnlyList<RegistryRow> Rows(Tweak tweak, TweakContext c) => CatalogData.Rows(tweak.Id);
}
