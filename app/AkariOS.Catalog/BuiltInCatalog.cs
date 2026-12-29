using AkariOS.Catalog.Catalog;
using AkariOS.Catalog.Catalog.Customize;
using AkariOS.Catalog.Catalog.Optimize;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog;

/// <summary>
/// The built-in catalog, authored directly in the state/target/effect model. This is the single source of
/// settings and navigation metadata read by the App.
/// </summary>
public static class BuiltInSettingsCatalog
{
    private static readonly Lazy<Data> Cached = new(
        () =>
        {
            var settings = new List<Setting>();
            settings.AddRange(WindowsThemesCatalog.All);
            settings.AddRange(TaskbarCatalog.All);
            settings.AddRange(StartMenuCatalog.All);
            settings.AddRange(ExplorerCatalog.All);
            settings.AddRange(ContextMenuCatalog.All);
            settings.AddRange(TimeRegionLanguageCatalog.All);
            settings.AddRange(PrivacyCatalog.All);
            settings.AddRange(PowerCatalog.All);
            settings.AddRange(GamingPerformanceCatalog.All);
            settings.AddRange(UpdatesCatalog.All);
            settings.AddRange(NotificationsCatalog.All);
            settings.AddRange(SoundCatalog.All);
            settings.AddRange(AkariSafeCustomizeCatalog.All);
            settings.AddRange(AkariSafeCustomizeSpecialsCatalog.All);
            settings.AddRange(AkariSafeContextMenuCatalog.All);
            settings.AddRange(AkariSafeOptimizeCatalog.All);
            settings.AddRange(AkariSafeOptimizeSpecialsCatalog.All);
            return new Data(CatalogMetadata.Manifest, settings);
        },
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Section and category metadata for navigation.</summary>
    public static CatalogManifest Manifest => Cached.Value.Manifest;

    /// <summary>Every catalog setting, before machine scoping.</summary>
    public static IReadOnlyList<Setting> Settings => Cached.Value.Settings;

    private sealed record Data(CatalogManifest Manifest, IReadOnlyList<Setting> Settings);
}
