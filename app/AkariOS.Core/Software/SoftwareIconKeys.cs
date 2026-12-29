namespace AkariOS.Core.Software;

/// <summary>Derives the icon-pack key for a software entry (see docs/design/software-manager.md §10).</summary>
public static class SoftwareIconKeys
{
    public const string ExternalPrefix = "icons/external/";
    public const string WindowsPrefix = "icons/windows/";

    public static string? For(SoftwareItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!string.IsNullOrWhiteSpace(item.IconKey))
        {
            return item.IconKey;
        }

        if (item.Tab == SoftwareTab.ExternalApps)
        {
            var key = item.PreferredWinGetId ?? item.ChocoPackageId
                ?? (item.Id.StartsWith(SoftwareCatalogValidator.PrefixExternal, StringComparison.Ordinal)
                    ? item.Id[SoftwareCatalogValidator.PrefixExternal.Length..]
                    : item.Id);
            return ExternalPrefix + key.ToLowerInvariant() + ".png";
        }

        switch (item.Kind)
        {
            case SoftwareKind.Capability:
                return string.IsNullOrEmpty(item.CapabilityName) ? null : WindowsPrefix + item.CapabilityName.ToLowerInvariant() + ".png";

            case SoftwareKind.OptionalFeature:
                return string.IsNullOrEmpty(item.OptionalFeatureName) ? null : WindowsPrefix + item.OptionalFeatureName.ToLowerInvariant() + ".png";
        }

        if (item.AppxPackageNames.Count > 0)
        {
            return WindowsPrefix + item.AppxPackageNames[0].ToLowerInvariant() + ".png";
        }

        if (item.PreferredWinGetId is { } winGet)
        {
            return ExternalPrefix + winGet.ToLowerInvariant() + ".png";
        }

        return null;
    }
}
