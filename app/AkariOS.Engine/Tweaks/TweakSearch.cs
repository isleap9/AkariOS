using AkariOS.Core.Data;

namespace AkariOS.Core.Tweaks;

/// <summary>A Tweak the search found; Target: the registry value that matched, when the match was in one.</summary>
public sealed record TweakMatch(Tweak Tweak, string? Target);

/// <summary>
/// The native app's search (after Akari Dash's TweakSearch): everything <see cref="Catalogue.List"/> finds, plus Category,
/// Section, id, a Choice's labels, the registry values a Tweak writes ("HwSchMode", or part of their path when the query
/// has a backslash) and several words each found somewhere; the best match first. Pure.
/// </summary>
public static class TweakSearch
{
    private enum Rank { NameStart, NameWord, Name, Page, OptionOrId, Target, Description, Words, None }

    /// <summary>The matches, best first (then in the Catalogue's page order); an empty query finds nothing.</summary>
    public static IReadOnlyList<TweakMatch> Find(IReadOnlyList<Tweak> catalogue, string query, int limit = int.MaxValue)
    {
        var q = query.Trim();
        if (q.Length == 0) return [];
        var words = q.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var order = Catalogue.Pages(catalogue).SelectMany(s => s.Pages).Select((p, i) => (p.Key, i)).ToDictionary(x => x.Key, x => x.i);
        return [.. catalogue.Select(t => (Tweak: t, Found: Match(t, q, words))).Where(x => x.Found.Rank != Rank.None)
            .OrderBy(x => x.Found.Rank).ThenBy(x => order[Catalogue.Key(x.Tweak)])
            .Take(limit).Select(x => new TweakMatch(x.Tweak, x.Found.Target))];
    }

    private static (Rank Rank, string? Target) Match(Tweak t, string q, string[] words)
    {
        if (t.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return (Rank.NameStart, null);
        if (WordStarts(t.Name, q)) return (Rank.NameWord, null);
        if (Has(t.Name, q)) return (Rank.Name, null);
        if (Has(Catalogue.Placement(t).Category, q) || Has(Catalogue.HeaderOf(Catalogue.Placement(t).Section), q)) return (Rank.Page, null);
        if (Has(t.Id, q) || t.Choices.Any(c => Has(c.Label, q))) return (Rank.OptionOrId, null);
        if (Targets(t, q).FirstOrDefault(x => Has(x, q)) is { } target) return (Rank.Target, target);
        // PowerShell's -like, as the Catalogue's own search: * and ? are wildcards
        if (Has(t.Description, q) || DataValues.Like($"{t.Name} {t.Description}", $"*{q}*")) return (Rank.Description, null);
        if (words.Length > 1)
        {
            var all = string.Join('\n', new[] { t.Name, t.Description, t.Category, Catalogue.HeaderOf(t.Section), t.Id }
                .Concat(t.Choices.Select(c => c.Label)).Concat(Targets(t, q)));
            if (words.All(w => Has(all, w))) return (Rank.Words, null);
        }
        return (Rank.None, null);
    }

    // what its rows are called in the registry: the value (and the entry a row owns), a key row's last part; whole paths
    // for a query with a backslash
    private static IEnumerable<string> Targets(Tweak t, string q) => (t.Registry ?? []).Select(r =>
        q.Contains('\\') ? (r.Name is null ? r.Path : $@"{r.Path}\{r.Name}")
        : r.Name is null or "(default)" ? r.Path[(r.Path.LastIndexOf('\\') + 1)..]
        : r.Entry is null ? r.Name : $"{r.Name} {r.Entry}");

    private static bool Has(string? text, string q) => text is not null && text.Contains(q, StringComparison.OrdinalIgnoreCase);

    private static bool WordStarts(string text, string q)
    {
        for (var at = text.IndexOf(q, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(q, at + 1, StringComparison.OrdinalIgnoreCase))
            if (at == 0 || !char.IsLetterOrDigit(text[at - 1])) return true;
        return false;
    }
}
