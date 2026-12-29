using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Catalog;

/// <summary>The built-in catalog: the C# Tweak definitions plus the Entries of every data-list Group.</summary>
public static class BuiltInCatalog
{
    /// <summary>Requires values the engine knows (Test-AkariRequirement).</summary>
    public static readonly IReadOnlyList<string> Requirements = ["Win10", "Win11", "Win11-24H2", "Win11-26H2", "Laptop", "Desktop", "Home", "Pro", "NVIDIA", "AMD", "Intel"];

    public static LoadResult Load(IReadOnlyDictionary<string, ITweakCode> codes)
    {
        var tweaks = new List<Tweak>(BuiltInTweaks.Tweaks);
        foreach (var t in tweaks)
            if (t.NeedsCode) t.Code = codes.GetValueOrDefault(t.Id);
        foreach (var g in BuiltInTweaks.Groups)
        {
            if (!g.EntryKind.Rows) continue;
            foreach (var row in g.Rows) tweaks.Add(CatalogEntries.NewEntry(g, row));
        }
        return new LoadResult(tweaks, BuiltInTweaks.Groups, []);
    }
}
