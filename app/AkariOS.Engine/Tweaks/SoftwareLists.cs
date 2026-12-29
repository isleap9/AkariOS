using System.Globalization;
using AkariOS.Core.Data;

namespace AkariOS.Core.Tweaks;

/// <summary>How the Software page draws its apps (Akari-Tool's view switch, ADR 0014): store cards, a table, one-line rows.</summary>
public enum AppView { Card, Table, Compact }

/// <summary>The Software page's Sort (Akari-Tool's): by name either way, or installed apps first or last.</summary>
public enum AppSort { NameAsc, NameDesc, InstalledFirst, NotInstalledFirst }

/// <summary>One heading of the Software page: its title and the apps under it, in the order shown.</summary>
public sealed record AppSection<T>(string Title, IReadOnlyList<T> Items);

/// <summary>
/// The Software page's lists (native only, N3 of app/PLAN-akari-tool.md): External apps in sections, one per AppType in
/// <see cref="AppLists.Types"/> order, then Other, then the Store apps the debloat removed; the search over every section
/// (name, description, type), empty sections left out; each section sorted. Pure: the page's view models hand it their
/// items.
/// </summary>
public static class SoftwareLists
{
    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

    public const string Other = "Other";

    /// <summary>The Sort dropdown's labels, in <see cref="AppSort"/> order.</summary>
    public static IReadOnlyList<string> SortLabels { get; } = ["Name (A to Z)", "Name (Z to A)", "Installed first", "Not installed first"];

    /// <summary>The view switch's labels, in <see cref="AppView"/> order.</summary>
    public static IReadOnlyList<string> ViewLabels { get; } = ["Cards", "Table", "Compact"];

    /// <summary>The sections in their order: AppLists.Types, Other, the Store's restores.</summary>
    public static IReadOnlyList<string> Order { get; } = [.. AppLists.Types, Other, AppLists.DownloadRestore];

    /// <summary>An install's section: its AppType, Other for one not in the list, the Store's restores apart.</summary>
    public static string Section(Tweak t)
    {
        if (string.Equals(t.AppType, AppLists.RestoreType, StringComparison.OrdinalIgnoreCase)) return AppLists.DownloadRestore;
        return Order.FirstOrDefault(x => x != AppLists.DownloadRestore && string.Equals(x, t.AppType, StringComparison.OrdinalIgnoreCase)) ?? Other;
    }

    /// <summary>The search: the name, description or type holds the query (case ignored); an empty query matches all.</summary>
    public static bool Matches(Tweak t, string query)
    {
        var q = query.Trim();
        if (q.Length == 0) return true;
        var like = $"*{q}*";
        return DataValues.Like(t.Name, like) || DataValues.Like(t.Description ?? "", like) || DataValues.Like(t.AppType ?? "", like);
    }

    /// <summary>Items in the Sort's order: by name (the culture's order, case ignored, then by id), installed ones first or
    /// last keeping the name order within each.</summary>
    public static IReadOnlyList<T> Sort<T>(IEnumerable<T> items, Func<T, Tweak> tweak, Func<T, bool> installed, AppSort sort)
    {
        var byName = sort == AppSort.NameDesc
            ? items.OrderByDescending(i => tweak(i).Name, ByName).ThenByDescending(i => tweak(i).Id, StringComparer.Ordinal)
            : items.OrderBy(i => tweak(i).Name, ByName).ThenBy(i => tweak(i).Id, StringComparer.Ordinal);
        return sort switch
        {
            AppSort.InstalledFirst => [.. byName.OrderBy(i => installed(i) ? 0 : 1)],
            AppSort.NotInstalledFirst => [.. byName.OrderBy(i => installed(i) ? 1 : 0)],
            _ => [.. byName],
        };
    }

    /// <summary>External apps' sections: the items the query matches, under their section in <see cref="Order"/>, each
    /// sorted; a section with none left out.</summary>
    public static IReadOnlyList<AppSection<T>> Sections<T>(IEnumerable<T> items, Func<T, Tweak> tweak, Func<T, bool> installed, string query, AppSort sort)
    {
        var shown = items.Where(i => Matches(tweak(i), query)).ToList();
        return [.. Order
            .Select(s => new AppSection<T>(s, Sort(shown.Where(i => Section(tweak(i)) == s), tweak, installed, sort)))
            .Where(s => s.Items.Count > 0)];
    }
}
