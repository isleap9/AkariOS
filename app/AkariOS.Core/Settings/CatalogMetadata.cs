namespace AkariOS.Core.Settings;

/// <summary>One navigable category of the built-in catalog.</summary>
public sealed record CatalogCategory(string Id, string Name, string Description, int Order, string Glyph = "");

/// <summary>One top-level section (Optimize or Customize) and its categories.</summary>
public sealed record CatalogSection(string Id, string Name, string Description, int Order, IReadOnlyList<CatalogCategory> Categories);

/// <summary>Section and category metadata for navigation, owned by the catalog rather than by the App.</summary>
public sealed record CatalogManifest(IReadOnlyList<CatalogSection> Sections)
{
    public CatalogSection? FindSection(string sectionId)
        => Sections.FirstOrDefault(section => string.Equals(section.Id, sectionId, StringComparison.OrdinalIgnoreCase));

    public CatalogCategory? FindCategory(string categoryId)
        => Sections.SelectMany(section => section.Categories)
            .FirstOrDefault(category => string.Equals(category.Id, categoryId, StringComparison.OrdinalIgnoreCase));

    public CatalogSection? FindSectionForCategory(string categoryId)
        => Sections.FirstOrDefault(section =>
            section.Categories.Any(category => string.Equals(category.Id, categoryId, StringComparison.OrdinalIgnoreCase)));

    public IReadOnlyList<CatalogCategory> GetCategories(string sectionId)
        => FindSection(sectionId)?.Categories
            .OrderBy(category => category.Order)
            .ThenBy(category => category.Name, StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
}
