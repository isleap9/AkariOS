using AkariOS.Core.Tweaks;

namespace AkariOS.App.Shell;

/// <summary>A NavigationView entry: its key (the PowerShell app's page name), label, Segoe Fluent glyph, children.</summary>
public sealed record NavEntry(string Key, string Label, string Glyph, IReadOnlyList<NavEntry> Children)
{
    public NavEntry(string key, string label, string glyph) : this(key, label, glyph, []) { }
}

public enum NavPage { Home, Settings, Catalogue, Install, Downloads, Unattend, Iso, Quick, Graphics, Placeholder }

/// <summary>A search box suggestion: the Tweak's name, its Section › Category under it, and the registry value that matched.</summary>
public sealed record SearchSuggestion(Tweak Tweak, string? Target = null)
{
    public string Name => Tweak.Name;
    public string Where { get { var p = Catalogue.Placement(Tweak); return $"{Catalogue.HeaderOf(p.Section)} > {Catalogue.CategoryLabel(p.Category)}{(Target is null ? "" : " - " + Target)}"; } }
    public override string ToString() => Tweak.Name;
}

/// <summary>A key's page: its kind, the page key it shows, the nav item to select (null: none), a search query.</summary>
public sealed record NavRoute(NavPage Page, string Key, string? NavKey, string Query);

/// <summary>A heading in the pane and the items under it ("" = no heading: Home).</summary>
public sealed record NavGroup(string Title, IReadOnlyList<NavEntry> Items);

/// <summary>
/// The left NavigationView: Home, Install AkariOS, Optimize (its five Sections and their Categories open from the
/// page's crumbs and chips), Quick toggles, Software (Windows apps and External apps as tabs), Graphics cards,
/// Install USB, ISO Builder; Settings in the footer. Every catalogue page selects Optimize. Pure: the window builds
/// from it.
/// </summary>
public static class NavTable
{
    public const string Settings = "Settings";
    public const string Install = "Install AkariOS";
    public const string Optimize = "Optimize";
    public const string Customize = "Customize";
    public const string Hardware = "Hardware";
    public const string Advanced = "Advanced";
    public const string Tools = "Tools";
    public const string Quick = "Quick toggles";
    public const string Software = "Software";
    public const string Graphics = "Graphics cards";
    public const string WindowsApps = "Windows apps";
    public const string ExternalApps = "External apps";

    // Shell.ps1's icons in Segoe Fluent Icons (Segoe MDL2 Assets on Windows 10)
    public static string SectionGlyph(string section) => SectionGlyphs.GetValueOrDefault(section, "\uE713");

    private static readonly IReadOnlyDictionary<string, string> SectionGlyphs = new Dictionary<string, string>
    {
        ["Optimize"] = "\uEC4A", ["Customize"] = "\uE771", ["Hardware"] = "\uE950", ["Advanced"] = "\uEA18", ["Tools"] = "\uE90F",
    };

    /// <summary>One group with no heading: the Windows 11 Settings-style pane has none.</summary>
    public static IReadOnlyList<NavGroup> Groups { get; } =
    [
        new("",
        [
            new("Home", "Home", "\uE80F"),
            new(Install, Install, "\uE945"),
            new(Optimize, Optimize, "\uEC4A"),
            new(Quick, Quick, "\uE930"),
            new(Software, Software, "\uE71D"),
            new(Graphics, Graphics, "\uE7F4"),
            new("Install USB", "Install USB", "\uE88E"),
            new("ISO Builder", "ISO Builder", "\uE958"),
        ]),
    ];

    /// <summary>The pane's items in order, without the headings.</summary>
    public static IReadOnlyList<NavEntry> Menu { get; } = [.. Groups.SelectMany(g => g.Items)];

    public static IReadOnlyList<NavEntry> Footer { get; } = [new(Settings, "Settings", "\uE713")];

    /// <summary>A Category shown on another Category's page (under its own heading). None since ADR 0015: every Category
    /// is on its own Section's page again.</summary>
    public static IReadOnlyDictionary<string, string> Joined { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The Categories shown on a Category's page besides its own.</summary>
    public static IReadOnlyList<string> JoinedInto(string key) =>
        [.. Joined.Where(j => string.Equals(j.Value, key, StringComparison.OrdinalIgnoreCase)).Select(j => j.Key)];

    /// <summary>Every entry, children too.</summary>
    public static IEnumerable<NavEntry> All => Menu.Concat(Footer).SelectMany(e => e.Children.Prepend(e));

    public static NavEntry? Find(string key) => All.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>A search's page key (the search box's query): the Catalogue's results.</summary>
    public const string SearchPrefix = "Search:";

    /// <summary>
    /// Where a key goes: every catalogue Section and Category is a Catalogue page selecting the Optimize item; a
    /// search = the results (no item); Software = its page on the tab it was on, Windows apps / External apps (Home's
    /// links, the old Downloads and Remove apps) = Software on that tab; else the page itself.
    /// </summary>
    public static NavRoute Route(string key)
    {
        if (key.StartsWith(SearchPrefix, StringComparison.Ordinal)) return new(NavPage.Catalogue, "", null, key[SearchPrefix.Length..]);
        if (key == Optimize) return new(NavPage.Catalogue, Catalogue.Prefix + Optimize, Optimize, "");
        if (key is Customize or Hardware or Advanced or Tools)
            return new(NavPage.Catalogue, Catalogue.Prefix + key, Optimize, "");
        if (key.StartsWith(Catalogue.Prefix, StringComparison.Ordinal))
        {
            if (Joined.TryGetValue(key, out var into)) key = into;
            return new(NavPage.Catalogue, key, Optimize, "");
        }
        return key switch
        {
            "Home" => new(NavPage.Home, key, key, ""),
            Settings => new(NavPage.Settings, key, key, ""),
            Install => new(NavPage.Install, key, key, ""),
            Quick => new(NavPage.Quick, key, key, ""),
            Graphics => new(NavPage.Graphics, key, key, ""),
            // Software: the tab it was on; Downloads and Remove apps (the old pages) are its Windows apps
            Software => new(NavPage.Downloads, Software, Software, ""),
            WindowsApps or "Downloads" or "Remove apps" => new(NavPage.Downloads, WindowsApps, Software, ViewModels.DownloadsViewModel.WindowsSection),
            ExternalApps => new(NavPage.Downloads, ExternalApps, Software, ViewModels.DownloadsViewModel.ExternalSection),
            // Open-AkariPage: 'Unattend Generator' is Install USB
            "Install USB" or "Unattend Generator" => new(NavPage.Unattend, "Install USB", "Install USB", ""),
            "ISO Builder" => new(NavPage.Iso, key, key, ""),
            _ => new(NavPage.Placeholder, key, key, ""),
        };
    }

    /// <summary>The batch that brings a page still to come.
    /// Every page is built now (W8 brought the last): none.</summary>
    public static string? ComingWith(string key) => null;
}
