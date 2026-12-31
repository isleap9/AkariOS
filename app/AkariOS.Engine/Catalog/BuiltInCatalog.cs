using AkariOS.Core.Data;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Catalog;

/// <summary>The built-in catalog: the C# Tweak definitions plus the Entries of every data-list Group.</summary>
public static class BuiltInCatalog
{
    /// <summary>Requires values the engine knows (Test-AkariRequirement).</summary>
    public static readonly IReadOnlyList<string> Requirements = ["Win10", "Win11", "Win11-24H2", "Win11-26H2", "Laptop", "Desktop", "Home", "Pro", "NVIDIA", "AMD", "Intel"];

    public static LoadResult Load(IReadOnlyDictionary<string, ITweakCode> codes)
    {
        // the appx group also carries the two lite setup script removals its old row list lacked
        var groups = BuiltInTweaks.Groups.ToList();
        var at = groups.FindIndex(g => g.Id == "appx");
        if (at >= 0)
        {
            var g = groups[at];
            groups[at] = new TweakGroup
            {
                Id = g.Id, Name = g.Name, Description = g.Description, Section = g.Section, Category = g.Category,
                Risk = g.Risk, EntryKind = g.EntryKind, KeepNames = g.KeepNames, AppType = g.AppType, Source = g.Source,
                Rows = [.. g.Rows,
                    DataMap.Of(("Name", "Microsoft.Edge.GameAssist"), ("Display", "Edge Game Assist"), ("Description", "Browser sidebar for games from Microsoft Edge"), ("Risk", "Safe")),
                    DataMap.Of(("Name", "Microsoft.GamingServices"), ("Display", "Gaming Services"), ("Description", "Needed by Game Pass games"), ("Risk", "Safe"))],
            };
        }
        var tweaks = new List<Tweak>(BuiltInTweaks.Tweaks);
        tweaks.AddRange(LiteTweaks.All);
        foreach (var t in tweaks)
            if (t.NeedsCode) t.Code = codes.GetValueOrDefault(t.Id);
        foreach (var g in groups)
        {
            if (!g.EntryKind.Rows) continue;
            foreach (var row in g.Rows) tweaks.Add(CatalogEntries.NewEntry(g, row));
        }
        return new LoadResult(tweaks, groups, []);
    }
}
