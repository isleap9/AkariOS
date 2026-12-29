namespace AkariOS.Core.Software;

/// <summary>Where an available update for one external catalog entry comes from.</summary>
public sealed record ExternalUpdateInfo(string Version, UpdateVia Via);

/// <summary>
/// Pure detection of which catalog entries are installed and which external entries have an update available.
/// Shared by the Software page and the Home overview so both always agree.
/// </summary>
public static class SoftwareStateDetector
{
    public static (bool Installed, bool Partial) DetectWindows(
        SoftwareItem item,
        AppxInventorySnapshot snapshot,
        IReadOnlySet<string> winGetIds,
        IReadOnlySet<string> chocoIds,
        Func<string, bool> pathExists)
    {
        switch (item.Kind)
        {
            case SoftwareKind.Capability:
                return (snapshot.InstalledCapabilities.Any(name =>
                    name.Equals(item.CapabilityName, StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith((item.CapabilityName ?? "") + "~", StringComparison.OrdinalIgnoreCase)), false);

            case SoftwareKind.OptionalFeature:
                return (snapshot.OptionalFeatureStates.TryGetValue(item.OptionalFeatureName ?? "", out var state)
                        && state.Equals("Enabled", StringComparison.OrdinalIgnoreCase), false);

            case SoftwareKind.AppxPackage:
                var installed = item.AppxPackageNames.Any(snapshot.InstalledPackages.Contains);
                // Desktop programs registered as AppX (Edge) also count as installed while their files are still present.
                if (!installed && item.DetectionPaths.Any(path => SafePathExists(path, pathExists)))
                {
                    installed = true;
                }

                var provisionedOnly = !installed && item.AppxPackageNames.Any(snapshot.ProvisionedPackages.Contains);
                return (installed, provisionedOnly);

            default:
                if (item.AppxPackageNames.Count > 0)
                {
                    return (item.AppxPackageNames.Any(snapshot.InstalledPackages.Contains), false);
                }

                return ((item.PreferredWinGetId is { } id && winGetIds.Contains(id))
                        || (item.ChocoPackageId is { } choco && chocoIds.Contains(choco)), false);
        }
    }

    public static bool DetectExternal(
        SoftwareItem item,
        AppxInventorySnapshot snapshot,
        IReadOnlySet<string> winGetIds,
        IReadOnlySet<string> chocoIds)
    {
        if (item.WinGetPackageIds.Any(winGetIds.Contains))
        {
            return true;
        }

        if (item.AppxPackageNames.Any(snapshot.InstalledPackages.Contains))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(item.ChocoPackageId) && chocoIds.Contains(item.ChocoPackageId!))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Finds a strictly newer version for an installed external catalog entry: WinGet state first, then Chocolatey outdated.
    /// </summary>
    public static ExternalUpdateInfo? FindExternalUpdate(
        SoftwareItem item,
        IReadOnlyList<WinGetInstalledPackage> winGetPackages,
        IReadOnlyDictionary<string, string>? chocoOutdated)
    {
        foreach (var id in item.WinGetPackageIds)
        {
            var package = winGetPackages.FirstOrDefault(candidate => string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
            if (package is not null
                && SoftwareVersion.IsUpdate(package.AvailableVersion, package.Version))
            {
                return new ExternalUpdateInfo(
                    package.AvailableVersion!,
                    string.Equals(package.SourceName, "msstore", StringComparison.OrdinalIgnoreCase) ? UpdateVia.Store : UpdateVia.WinGet);
            }
        }

        if (!string.IsNullOrEmpty(item.ChocoPackageId)
            && chocoOutdated is not null
            && chocoOutdated.TryGetValue(item.ChocoPackageId!, out var chocoVersion)
            && !string.IsNullOrWhiteSpace(chocoVersion))
        {
            return new ExternalUpdateInfo(chocoVersion, UpdateVia.Chocolatey);
        }

        return null;
    }

    private static bool SafePathExists(string rawPath, Func<string, bool> pathExists)
    {
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(rawPath);
            return expanded.Length > 0 && !expanded.Contains('%') && pathExists(expanded);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
