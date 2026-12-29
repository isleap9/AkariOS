using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Sources;

namespace AkariOS.App.Shell;

/// <summary>A titled section of a Category's page: its page (<c>Optimize/Gaming</c>), title and Tweak ids in order.</summary>
public sealed record SettingSection(string Page, string Name, IReadOnlyList<string> Tweaks);

/// <summary>
/// The setting pages' sections (Akari-Tool's look, ADR 0014; both apps since ADR 0017), read from
/// src/UI/SettingGroups.psd1 (the PowerShell app's Get-AkariSettingSections). A Category with none listed is one
/// section with no title.
/// </summary>
public static class SettingGroups
{
    public const string File = "src/UI/SettingGroups.psd1";

    public static IReadOnlyList<SettingSection> All { get; } = Read(new EmbeddedSourceFiles());

    /// <summary>The rows of <see cref="File"/>: <c>Groups = @(@{ Page; Name; Tweaks })</c>.</summary>
    public static IReadOnlyList<SettingSection> Read(ISourceFiles files)
    {
        var h = CatalogData.File(File);
        static string S(DataMap t, string k) => DataValues.Text(t.Get(k)) ?? "";
        return [.. DataValues.AsList(h.Get("Groups")).OfType<DataMap>()
            .Select(r => new SettingSection(S(r, "Page"), S(r, "Name"),
                [.. DataValues.AsList(r.Get("Tweaks")).Select(DataValues.Text).OfType<string>()]))];
    }

    /// <summary>A Category page's sections (its key: <c>Catalogue:Optimize/Gaming</c>), in order; none = one untitled.</summary>
    public static IReadOnlyList<SettingSection> Of(string key, IReadOnlyList<SettingSection>? all = null)
    {
        var page = key.StartsWith(Core.Tweaks.Catalogue.Prefix, StringComparison.Ordinal) ? key[Core.Tweaks.Catalogue.Prefix.Length..] : key;
        var found = (all ?? All).Where(s => string.Equals(s.Page, page, StringComparison.OrdinalIgnoreCase)).ToList();
        // Placement's page keys differ from the shared file's older Category names.
        if (found.Count == 0)
        {
            var alias = page switch
            {
                "Customize/Visual effects" => "Optimize/Visual effects",
                "Optimize/Updates" => "Optimize/Update",
                _ => null,
            };
            if (alias is not null)
                found = (all ?? All).Where(s => string.Equals(s.Page, alias, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return found;
    }
}
