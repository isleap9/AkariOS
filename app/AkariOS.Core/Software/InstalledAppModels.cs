using System.Text.RegularExpressions;

namespace AkariOS.Core.Software;

/// <summary>One installed package as reported by WinGet (COM walk or export fallback).</summary>
public sealed record WinGetInstalledPackage(string Id, string Name, string? Version, string? SourceName, string? AvailableVersion)
{
    public IReadOnlyList<string> ProductCodes { get; init; } = [];

    public IReadOnlyList<string> PackageFamilyNames { get; init; } = [];
}

public enum InstalledAppKind
{
    Program,
    StoreApp,
}

public enum UpdateVia
{
    None,
    WinGet,
    Store,
    Chocolatey,
}

/// <summary>One row of the Installed tab: a Win32 program from the Uninstall registry or a Store package.</summary>
public sealed record InstalledApp(string Key, string Name, InstalledAppKind Kind)
{
    public string? Publisher { get; init; }

    public string? Version { get; init; }

    public DateTime? InstalledOn { get; init; }

    public long? SizeBytes { get; init; }

    public string? WinGetId { get; init; }

    public string? MsStoreId { get; init; }

    public string? ChocoId { get; init; }

    public bool InstalledByChocolatey { get; init; }

    public string? RegistryKeyName { get; init; }

    public string? PackageName { get; init; }

    public string? AvailableVersion { get; init; }

    public UpdateVia UpdateVia { get; init; }

    public string? CatalogId { get; init; }

    /// <summary>The registered uninstall command for a program row (Win32 installs only).</summary>
    public string? UninstallString { get; init; }

    public bool PerUser { get; init; }

    public bool HasUpdate => UpdateVia != UpdateVia.None && !string.IsNullOrEmpty(AvailableVersion);
}

/// <summary>One key under an Uninstall registry root (raw values, before listing filters).</summary>
public sealed record UninstallRegistryEntry(string KeyName, bool PerUser, string DisplayName, string UninstallString)
{
    public bool IsSystemComponent { get; init; }

    public bool IsUpdate { get; init; }

    public string? Publisher { get; init; }

    public string? Version { get; init; }

    public DateTime? InstalledOn { get; init; }

    public long? SizeBytes { get; init; }

    /// <summary>True when the entry is something Programs and Features would list.</summary>
    public bool IsListed
        => !string.IsNullOrWhiteSpace(DisplayName) && !string.IsNullOrWhiteSpace(UninstallString) && !IsSystemComponent && !IsUpdate;
}

/// <summary>One Store package of the interactive user.</summary>
public sealed record StorePackage(string Name, string FamilyName, string DisplayName, string Version)
{
    public string? Publisher { get; init; }

    public DateTime? InstalledOn { get; init; }

    public bool IsFramework { get; init; }

    public bool IsResource { get; init; }

    public bool IsSystem { get; init; }
}

/// <summary>Result of scanning installed apps.</summary>
public sealed record InstalledAppsScan(IReadOnlyList<InstalledApp> Apps, bool UpdatesKnown);

/// <summary>Simple dotted version comparison for update checks (tolerates prefixes/suffixes).</summary>
public static class SoftwareVersion
{
    public static int Compare(string? left, string? right)
    {
        var a = Parse(left);
        var b = Parse(right);
        var length = Math.Max(a.Length, b.Length);
        for (var i = 0; i < length; i++)
        {
            var x = i < a.Length ? a[i] : 0;
            var y = i < b.Length ? b[i] : 0;
            if (x != y)
            {
                return x.CompareTo(y);
            }
        }

        return 0;
    }

    /// <summary>True when <paramref name="available"/> is strictly newer than <paramref name="installed"/>.</summary>
    public static bool IsUpdate(string? available, string? installed)
    {
        if (string.IsNullOrWhiteSpace(available) || string.IsNullOrWhiteSpace(installed))
        {
            return false;
        }

        if (string.Equals(available.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase)
            || string.Equals(installed.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Compare(available, installed) > 0;
    }

    private static int[] Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var parts = new List<int>();
        foreach (Match match in Regex.Matches(value, @"\d+"))
        {
            if (int.TryParse(match.Value, out var number))
            {
                parts.Add(number);
            }

            if (parts.Count == 8)
            {
                break;
            }
        }

        return [.. parts];
    }
}

/// <summary>Matches Uninstall registry entries against catalog fingerprints (names, keys, paths).</summary>
public static class UninstallMatcher
{
    /// <summary>
    /// Matches a display name against a fingerprint that may contain <c>{version}</c>, <c>{arch}</c>,
    /// <c>{locale}</c> placeholders and <c>|</c>-separated alternatives.
    /// </summary>
    public static bool MatchesDisplayName(string displayName, string? pattern)
    {
        if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        foreach (var alternative in pattern.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // Regex.Escape escapes '{' (as \{), not '}', so match each placeholder with its escaped opening brace.
            var regex = "^" + Regex.Escape(alternative)
                .Replace("\\{version}", @"[\w.\-+ ]*")
                .Replace("{version}", @"[\w.\-+ ]*")
                .Replace("\\{arch}", @"(?:x64|x86|arm64|64-bit|32-bit)?")
                .Replace("{arch}", @"(?:x64|x86|arm64|64-bit|32-bit)?")
                .Replace("\\{locale}", @"[\w\-]*")
                .Replace("{locale}", @"[\w\-]*")
                .Replace(@"\ \(", @"\s*\(") + "$";
            if (Regex.IsMatch(displayName.Trim(), regex, RegexOptions.IgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Matches a program's display name or registry key against a catalog item's hints.</summary>
    public static bool MatchesEntry(SoftwareItem item, UninstallRegistryEntry entry)
    {
        if (!string.IsNullOrEmpty(item.RegistryDisplayName) && MatchesDisplayName(entry.DisplayName, item.RegistryDisplayName))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(item.RegistrySubKeyName))
        {
            if (entry.KeyName.Contains(item.RegistrySubKeyName, StringComparison.OrdinalIgnoreCase)
                || item.RegistrySubKeyName.Contains(entry.KeyName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Some fingerprints are whole display-name patterns (for example "Mozilla Firefox {version} ({arch} {locale})").
            if (MatchesDisplayName(entry.DisplayName, item.RegistrySubKeyName))
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasFingerprint(SoftwareItem item)
        => !string.IsNullOrEmpty(item.RegistryDisplayName) || !string.IsNullOrEmpty(item.RegistrySubKeyName);
}

/// <summary>
/// Joins what each source knows about an installed app: Uninstall registry entries, Store packages, WinGet packages,
/// Chocolatey lists and the curated catalog.
/// </summary>
public static class InstalledAppsBuilder
{
    public const string ProgramKeyPrefix = "reg:";
    public const string StoreKeyPrefix = "appx:";

    public static InstalledAppsScan Build(
        IReadOnlyList<UninstallRegistryEntry> programs,
        IReadOnlyList<StorePackage> storePackages,
        IReadOnlyList<WinGetInstalledPackage> winGetPackages,
        IReadOnlySet<string> chocoInstalled,
        IReadOnlyDictionary<string, string>? chocoOutdated,
        SoftwareCatalog catalog,
        bool updatesKnown)
    {
        var byProductCode = new Dictionary<string, WinGetInstalledPackage?>(StringComparer.OrdinalIgnoreCase);
        var byFamilyName = new Dictionary<string, WinGetInstalledPackage>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in winGetPackages)
        {
            foreach (var code in package.ProductCodes)
            {
                if (!byProductCode.TryAdd(code, package) && byProductCode[code] is { } previous
                    && !string.Equals(previous.Id, package.Id, StringComparison.OrdinalIgnoreCase))
                {
                    byProductCode[code] = null;
                }
            }

            foreach (var family in package.PackageFamilyNames)
            {
                byFamilyName.TryAdd(family, package);
            }
        }

        var items = catalog.All.ToList();
        var apps = new List<InstalledApp>();

        foreach (var entry in programs)
        {
            var winGet = byProductCode.GetValueOrDefault(entry.KeyName);
            if (winGet?.SourceName is not null && ConflictsWithCatalog(winGet, entry, items))
            {
                winGet = null;
            }

            var definition = items.FirstOrDefault(item =>
                (UninstallMatcher.MatchesEntry(item, entry)
                 || (winGet?.SourceName is not null && MatchesPackage(item, winGet) && !UninstallMatcher.HasFingerprint(item))));

            apps.Add(WithSources(
                new InstalledApp($"{ProgramKeyPrefix}{(entry.PerUser ? "user" : "machine")}:{entry.KeyName}", entry.DisplayName, InstalledAppKind.Program)
                {
                    Publisher = entry.Publisher,
                    Version = entry.Version,
                    InstalledOn = entry.InstalledOn,
                    SizeBytes = entry.SizeBytes,
                    RegistryKeyName = entry.KeyName,
                    UninstallString = entry.UninstallString,
                    PerUser = entry.PerUser,
                },
                winGet, definition, chocoInstalled, chocoOutdated));
        }

        var programNames = new HashSet<string>(programs.Select(program => program.DisplayName), StringComparer.OrdinalIgnoreCase);
        var storeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in storePackages)
        {
            if (package.IsFramework || package.IsResource || package.IsSystem
                || programNames.Contains(package.DisplayName) || !storeNames.Add(package.Name))
            {
                continue;
            }

            var winGet = byFamilyName.GetValueOrDefault(package.FamilyName);
            var definition = items.FirstOrDefault(item =>
                item.AppxPackageNames.Contains(package.Name, StringComparer.OrdinalIgnoreCase)
                || (winGet?.SourceName == "msstore" && string.Equals(item.MsStoreId, winGet.Id, StringComparison.OrdinalIgnoreCase)));

            apps.Add(WithSources(
                new InstalledApp($"{StoreKeyPrefix}{package.FamilyName}", package.DisplayName, InstalledAppKind.StoreApp)
                {
                    Publisher = package.Publisher,
                    Version = package.Version,
                    InstalledOn = package.InstalledOn,
                    PackageName = package.Name,
                },
                winGet, definition, chocoInstalled, chocoOutdated));
        }

        return new InstalledAppsScan(apps.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList(), updatesKnown);
    }

    private static bool ConflictsWithCatalog(WinGetInstalledPackage package, UninstallRegistryEntry entry, IReadOnlyList<SoftwareItem> catalog)
    {
        var found = false;
        foreach (var item in catalog)
        {
            if (!MatchesPackage(item, package))
            {
                continue;
            }

            if (!UninstallMatcher.HasFingerprint(item) || UninstallMatcher.MatchesEntry(item, entry))
            {
                return false;
            }

            found = true;
        }

        return found;
    }

    private static bool MatchesPackage(SoftwareItem item, WinGetInstalledPackage package)
        => item.WinGetPackageIds.Contains(package.Id, StringComparer.OrdinalIgnoreCase)
           || (package.SourceName == "msstore" && string.Equals(item.MsStoreId, package.Id, StringComparison.OrdinalIgnoreCase));

    private static InstalledApp WithSources(
        InstalledApp app,
        WinGetInstalledPackage? winGet,
        SoftwareItem? definition,
        IReadOnlySet<string> chocoInstalled,
        IReadOnlyDictionary<string, string>? chocoOutdated)
    {
        var winGetId = winGet?.SourceName == "winget" ? winGet.Id : definition?.PreferredWinGetId;
        var msStoreId = winGet?.SourceName == "msstore" ? winGet.Id : definition?.MsStoreId;
        var chocoId = definition?.ChocoPackageId;
        var installedByChocolatey = chocoId is not null && chocoInstalled.Contains(chocoId);

        var winGetUnknown = string.Equals(winGet?.Version?.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);
        var winGetVersion = winGetUnknown ? app.Version : winGet?.Version;
        var hasIndependentVersion = app.Kind == InstalledAppKind.StoreApp;
        var installedVersion = hasIndependentVersion && (winGetVersion is null || SoftwareVersion.Compare(app.Version, winGetVersion) > 0)
            ? app.Version
            : winGetVersion;

        var winGetUpdate = !installedByChocolatey && winGet?.AvailableVersion is { } offered
            && (winGetUnknown ? SoftwareVersion.Compare(offered, installedVersion) > 0 : SoftwareVersion.Compare(offered, installedVersion) > 0);

        var (updateVia, availableVersion, version) =
            installedByChocolatey && chocoOutdated is not null && chocoOutdated.TryGetValue(chocoId!, out var chocoVersion)
                ? (UpdateVia.Chocolatey, chocoVersion, app.Version)
                : winGetUpdate && winGet!.SourceName == "msstore"
                    ? (UpdateVia.Store, winGet.AvailableVersion, installedVersion ?? app.Version)
                    : winGetUpdate
                        ? (UpdateVia.WinGet, winGet!.AvailableVersion, installedVersion ?? app.Version)
                        : (UpdateVia.None, null, app.Version);

        return app with
        {
            Version = version,
            WinGetId = winGetId,
            MsStoreId = msStoreId,
            ChocoId = chocoId,
            InstalledByChocolatey = installedByChocolatey,
            UpdateVia = updateVia,
            AvailableVersion = availableVersion,
            CatalogId = definition?.Id,
        };
    }
}
