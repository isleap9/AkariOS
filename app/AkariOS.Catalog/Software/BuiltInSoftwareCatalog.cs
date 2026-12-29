using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>The built-in software catalog: Windows apps, capabilities, optional features and external apps.</summary>
public static class BuiltInSoftwareCatalog
{
    private static readonly Lazy<SoftwareCatalog> Cached = new(
        () => new SoftwareCatalog(
            WindowsAppsCatalog.All,
            CapabilitiesCatalog.All,
            OptionalFeaturesCatalog.All,
            ExternalAppsCatalog.All),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static SoftwareCatalog Catalog => Cached.Value;

    public static IReadOnlyList<string> ExternalCategories => ExternalAppsCatalog.Categories;

    /// <summary>Runs the catalog validator; an empty list means the catalog is valid.</summary>
    public static IReadOnlyList<SoftwareIssue> Validate() => SoftwareCatalogValidator.Validate(Catalog);
}
