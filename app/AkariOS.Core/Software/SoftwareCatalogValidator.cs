using System.Text.RegularExpressions;

namespace AkariOS.Core.Software;

/// <summary>One software catalog validation problem.</summary>
public sealed record SoftwareIssue(string Code, string ItemId, string Message);

/// <summary>
/// Validates the built-in software catalog: identity and wording rules, identifier shapes, honest reinstall claims,
/// script bindings, protection rules and category consistency. Pure data checks; no OS access.
/// </summary>
public static class SoftwareCatalogValidator
{
    public const string PrefixExternal = "external-app-";

    /// <summary>Dedicated removal script ids mapped to their script/task names.</summary>
    public static IReadOnlyDictionary<string, string> DedicatedScripts { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["edge"] = "EdgeRemoval",
        ["onedrive"] = "OneDriveRemoval",
    };

    private static readonly Regex WinGetIdPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._+-]*\.[A-Za-z0-9._+-]+$", RegexOptions.Compiled);
    private static readonly Regex ChocoIdPattern = new(@"^[a-z0-9][a-z0-9._-]*$", RegexOptions.Compiled);
    private static readonly Regex StoreIdPattern = new(@"^(XP[A-Za-z0-9]{12}|[A-Za-z0-9]{12})$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CapabilityPattern = new(@"^[A-Za-z][A-Za-z0-9._-]*\.[A-Za-z0-9._-]+$", RegexOptions.Compiled);
    private static readonly Regex FeaturePattern = new(@"^[A-Za-z0-9][A-Za-z0-9._-]+$", RegexOptions.Compiled);
    private static readonly Regex AppxNamePattern = new(@"^[A-Za-z0-9][A-Za-z0-9._-]+$", RegexOptions.Compiled);

    public static IReadOnlyList<SoftwareIssue> Validate(SoftwareCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var issues = new List<SoftwareIssue>();
        var all = catalog.All.ToList();

        if (all.Count == 0)
        {
            issues.Add(new SoftwareIssue("SW-000", "", "The software catalog is empty."));
            return issues;
        }

        var ids = new Dictionary<string, SoftwareItem>(StringComparer.OrdinalIgnoreCase);
        var namesByTab = new Dictionary<(SoftwareTab Tab, string Name), string>();

        foreach (var item in all)
        {
            ValidateIdentity(item, ids, namesByTab, issues);
            ValidateWording(item, issues);
            ValidateKind(item, issues);
            ValidateIdentifiers(item, issues);
            ValidateReinstallClaim(item, issues);
            ValidateProtection(item, issues);
            ValidateScript(item, catalog, issues);
            ValidateCategory(item, issues);

            if (!string.IsNullOrWhiteSpace(item.IconKey) && string.IsNullOrWhiteSpace(item.IconKey.Trim()))
            {
                issues.Add(new SoftwareIssue("SW-070", item.Id, "Icon key must not be blank."));
            }
        }

        ValidateSections(catalog, issues);
        return issues;
    }

    private static void ValidateIdentity(
        SoftwareItem item,
        Dictionary<string, SoftwareItem> ids,
        Dictionary<(SoftwareTab, string), string> namesByTab,
        List<SoftwareIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            issues.Add(new SoftwareIssue("SW-001", "", $"An entry ('{item.Name}') has no id."));
            return;
        }

        if (ids.TryGetValue(item.Id, out var existing))
        {
            issues.Add(new SoftwareIssue("SW-002", item.Id, $"Duplicate id (also used by '{existing.Name}')."));
        }
        else
        {
            ids[item.Id] = item;
        }

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            issues.Add(new SoftwareIssue("SW-003", item.Id, "Name is required."));
        }
        else
        {
            var key = (item.Tab, item.Name.Trim().ToLowerInvariant());
            if (namesByTab.TryGetValue(key, out var otherId))
            {
                issues.Add(new SoftwareIssue("SW-004", item.Id, $"Duplicate name '{item.Name}' (also used by '{otherId}')."));
            }
            else
            {
                namesByTab[key] = item.Id;
            }
        }

        if (item.Tab == SoftwareTab.ExternalApps && !item.Id.StartsWith(PrefixExternal, StringComparison.Ordinal))
        {
            issues.Add(new SoftwareIssue("SW-005", item.Id, $"External app ids must start with '{PrefixExternal}'."));
        }

        if (item.Tab == SoftwareTab.WindowsApps && item.Id.StartsWith(PrefixExternal, StringComparison.Ordinal))
        {
            issues.Add(new SoftwareIssue("SW-006", item.Id, "Windows-tab entries must not use the external-app id prefix."));
        }
    }

    private static void ValidateWording(SoftwareItem item, List<SoftwareIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(item.Description) || item.Description.Trim().Length < SoftwarePolicy.MinimumDescriptionLength)
        {
            issues.Add(new SoftwareIssue("SW-010", item.Id, $"Description must be at least {SoftwarePolicy.MinimumDescriptionLength} characters and explain the item."));
        }

        foreach (var text in new[] { item.Id, item.Name, item.Description, item.Category, item.InstabilityWarning ?? "" })
        {
            if (text.Contains("winhance", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new SoftwareIssue("SW-011", item.Id, "Catalog text must be original AkariOS wording and must not mention Winhance."));
                break;
            }
        }

        if (item.InstabilityWarning is not null && string.IsNullOrWhiteSpace(item.InstabilityWarning))
        {
            issues.Add(new SoftwareIssue("SW-012", item.Id, "Instability warning text must not be blank when set."));
        }

        if (item.MachineWarning is not null)
        {
            if (string.IsNullOrWhiteSpace(item.MachineWarning.RegistryKey) || string.IsNullOrWhiteSpace(item.MachineWarning.Message))
            {
                issues.Add(new SoftwareIssue("SW-013", item.Id, "Machine warning needs both a registry key and a message."));
            }
        }
    }

    private static void ValidateKind(SoftwareItem item, List<SoftwareIssue> issues)
    {
        switch (item.Kind)
        {
            case SoftwareKind.AppxPackage:
                if (item.AppxPackageNames.Count == 0)
                {
                    issues.Add(new SoftwareIssue("SW-020", item.Id, "An AppX entry needs at least one package name."));
                }

                RequireEmpty(item.CapabilityName, "CapabilityName", item, issues);
                RequireEmpty(item.OptionalFeatureName, "OptionalFeatureName", item, issues);
                break;

            case SoftwareKind.Capability:
                if (string.IsNullOrWhiteSpace(item.CapabilityName))
                {
                    issues.Add(new SoftwareIssue("SW-021", item.Id, "A capability entry needs a CapabilityName."));
                }

                RequireEmpty(item.OptionalFeatureName, "OptionalFeatureName", item, issues);
                if (item.AppxPackageNames.Count > 0 || item.WinGetPackageIds.Count > 0 || !string.IsNullOrEmpty(item.ChocoPackageId) || !string.IsNullOrEmpty(item.MsStoreId))
                {
                    issues.Add(new SoftwareIssue("SW-022", item.Id, "A capability entry must not carry package-manager or AppX identifiers."));
                }

                break;

            case SoftwareKind.OptionalFeature:
                if (string.IsNullOrWhiteSpace(item.OptionalFeatureName))
                {
                    issues.Add(new SoftwareIssue("SW-023", item.Id, "An optional feature entry needs an OptionalFeatureName."));
                }

                RequireEmpty(item.CapabilityName, "CapabilityName", item, issues);
                if (item.AppxPackageNames.Count > 0 || item.WinGetPackageIds.Count > 0 || !string.IsNullOrEmpty(item.ChocoPackageId) || !string.IsNullOrEmpty(item.MsStoreId))
                {
                    issues.Add(new SoftwareIssue("SW-024", item.Id, "An optional feature entry must not carry package-manager or AppX identifiers."));
                }

                break;

            case SoftwareKind.DesktopApp:
                if (item.AppxPackageNames.Count == 0 && string.IsNullOrEmpty(item.WinGetPackageIds.FirstOrDefault())
                    && string.IsNullOrEmpty(item.ChocoPackageId) && string.IsNullOrEmpty(item.RegistrySubKeyName)
                    && string.IsNullOrEmpty(item.RegistryDisplayName) && item.DetectionPaths.Count == 0)
                {
                    issues.Add(new SoftwareIssue("SW-025", item.Id, "A desktop app entry needs at least one detection hint."));
                }

                break;

            case SoftwareKind.WinGetApp:
                if (item.AppxPackageNames.Count == 0 && item.WinGetPackageIds.Count == 0
                    && string.IsNullOrEmpty(item.ChocoPackageId) && string.IsNullOrEmpty(item.MsStoreId)
                    && item.DetectionPaths.Count == 0 && string.IsNullOrEmpty(item.RegistryDisplayName))
                {
                    issues.Add(new SoftwareIssue("SW-026", item.Id, "An external app needs a WinGet, Store or Chocolatey id or a detection hint."));
                }

                RequireEmpty(item.CapabilityName, "CapabilityName", item, issues);
                RequireEmpty(item.OptionalFeatureName, "OptionalFeatureName", item, issues);
                break;

            default:
                issues.Add(new SoftwareIssue("SW-027", item.Id, $"Unknown software kind '{item.Kind}'."));
                break;
        }
    }

    private static void RequireEmpty(string? value, string field, SoftwareItem item, List<SoftwareIssue> issues)
    {
        if (!string.IsNullOrEmpty(value))
        {
            issues.Add(new SoftwareIssue("SW-028", item.Id, $"{field} does not apply to a {item.Kind} entry."));
        }
    }

    private static void ValidateIdentifiers(SoftwareItem item, List<SoftwareIssue> issues)
    {
        foreach (var winGet in item.WinGetPackageIds)
        {
            if (string.IsNullOrWhiteSpace(winGet) || !WinGetIdPattern.IsMatch(winGet))
            {
                issues.Add(new SoftwareIssue("SW-030", item.Id, $"WinGet id '{winGet}' has an invalid shape."));
            }
        }

        if (item.WinGetPackageIds.Count != item.WinGetPackageIds.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        {
            issues.Add(new SoftwareIssue("SW-031", item.Id, "WinGet ids must be unique within an entry."));
        }

        if (!string.IsNullOrEmpty(item.ChocoPackageId) && !ChocoIdPattern.IsMatch(item.ChocoPackageId))
        {
            issues.Add(new SoftwareIssue("SW-032", item.Id, $"Chocolatey id '{item.ChocoPackageId}' must be lower-case and dot/dash separated."));
        }

        if (!string.IsNullOrEmpty(item.MsStoreId) && !StoreIdPattern.IsMatch(item.MsStoreId))
        {
            issues.Add(new SoftwareIssue("SW-033", item.Id, $"Store id '{item.MsStoreId}' has an invalid shape."));
        }

        if (!string.IsNullOrEmpty(item.CapabilityName) && !CapabilityPattern.IsMatch(item.CapabilityName))
        {
            issues.Add(new SoftwareIssue("SW-034", item.Id, $"Capability name '{item.CapabilityName}' has an invalid shape."));
        }

        if (!string.IsNullOrEmpty(item.OptionalFeatureName) && !FeaturePattern.IsMatch(item.OptionalFeatureName))
        {
            issues.Add(new SoftwareIssue("SW-035", item.Id, $"Optional feature name '{item.OptionalFeatureName}' has an invalid shape."));
        }

        foreach (var appx in item.AppxPackageNames)
        {
            if (string.IsNullOrWhiteSpace(appx) || !AppxNamePattern.IsMatch(appx))
            {
                issues.Add(new SoftwareIssue("SW-036", item.Id, $"AppX package name '{appx}' has an invalid shape."));
            }
        }

        if (item.AppxPackageNames.Count != item.AppxPackageNames.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        {
            issues.Add(new SoftwareIssue("SW-037", item.Id, "AppX package names must be unique within an entry."));
        }

        if (!string.IsNullOrEmpty(item.WinGetInstallerOverride) && item.WinGetPackageIds.Count == 0)
        {
            issues.Add(new SoftwareIssue("SW-038", item.Id, "A WinGet installer override needs a WinGet package id."));
        }
    }

    private static void ValidateReinstallClaim(SoftwareItem item, List<SoftwareIssue> issues)
    {
        if (!item.CanBeReinstalled)
        {
            return;
        }

        var hasRoute = item.Kind switch
        {
            SoftwareKind.AppxPackage => !string.IsNullOrEmpty(item.MsStoreId) || item.WinGetPackageIds.Count > 0 || !string.IsNullOrEmpty(item.ChocoPackageId),
            SoftwareKind.DesktopApp => !string.IsNullOrEmpty(item.MsStoreId) || item.WinGetPackageIds.Count > 0 || !string.IsNullOrEmpty(item.ChocoPackageId) || item.HasDedicatedScript,
            SoftwareKind.Capability => !string.IsNullOrEmpty(item.CapabilityName),
            SoftwareKind.OptionalFeature => !string.IsNullOrEmpty(item.OptionalFeatureName),
            SoftwareKind.WinGetApp => item.WinGetPackageIds.Count > 0 || !string.IsNullOrEmpty(item.ChocoPackageId) || !string.IsNullOrEmpty(item.MsStoreId),
            _ => false,
        };

        if (!hasRoute)
        {
            issues.Add(new SoftwareIssue("SW-040", item.Id, "CanBeReinstalled is true but no reinstall route (Store, WinGet, Chocolatey, DISM or dedicated script) exists."));
        }

        if (item.Kind == SoftwareKind.Capability && !item.CanBeReinstalled && item.CapabilityName is "OpenSSH.Client" or "OpenSSH.Server")
        {
            issues.Add(new SoftwareIssue("SW-041", item.Id, "OpenSSH capabilities can be re-added through Windows Capability, so CanBeReinstalled must stay true."));
        }
    }

    private static void ValidateProtection(SoftwareItem item, List<SoftwareIssue> issues)
    {
        if (item.Tab == SoftwareTab.ExternalApps)
        {
            return;
        }

        foreach (var package in item.AppxPackageNames)
        {
            if (SoftwarePolicy.IsProtectedAppx(package))
            {
                issues.Add(new SoftwareIssue("SW-050", item.Id, $"Protected package '{package}' must not be listed as removable."));
            }
        }

        if (!string.IsNullOrEmpty(item.CapabilityName) && SoftwarePolicy.IsProtectedCapability(item.CapabilityName))
        {
            issues.Add(new SoftwareIssue("SW-051", item.Id, $"Protected capability '{item.CapabilityName}' must not be listed as removable."));
        }

        if (!string.IsNullOrEmpty(item.OptionalFeatureName) && SoftwarePolicy.IsProtectedOptionalFeature(item.OptionalFeatureName))
        {
            issues.Add(new SoftwareIssue("SW-052", item.Id, $"Protected optional feature '{item.OptionalFeatureName}' must not be listed as removable."));
        }
    }

    private static void ValidateScript(SoftwareItem item, SoftwareCatalog catalog, List<SoftwareIssue> issues)
    {
        if (string.IsNullOrEmpty(item.RemovalScriptId))
        {
            if (!string.IsNullOrEmpty(item.RemovalScriptName) || item.RemovalScriptRunsAtStartup || item.AlsoRemoves.Count > 0)
            {
                issues.Add(new SoftwareIssue("SW-060", item.Id, "Script name/startup/also-removes need a RemovalScriptId."));
            }

            return;
        }

        if (item.Kind == SoftwareKind.WinGetApp)
        {
            issues.Add(new SoftwareIssue("SW-061", item.Id, "External apps cannot use a dedicated removal script."));
        }

        if (!DedicatedScripts.TryGetValue(item.RemovalScriptId, out var expectedName))
        {
            issues.Add(new SoftwareIssue("SW-062", item.Id, $"Unknown removal script id '{item.RemovalScriptId}'."));
            return;
        }

        if (!string.Equals(item.RemovalScriptName, expectedName, StringComparison.Ordinal))
        {
            issues.Add(new SoftwareIssue("SW-063", item.Id, $"Removal script id '{item.RemovalScriptId}' must use script name '{expectedName}'."));
        }

        foreach (var otherId in item.AlsoRemoves)
        {
            var other = catalog.Find(otherId);
            if (other is null)
            {
                issues.Add(new SoftwareIssue("SW-064", item.Id, $"AlsoRemoves references unknown id '{otherId}'."));
            }
            else if (other.Tab != SoftwareTab.WindowsApps)
            {
                issues.Add(new SoftwareIssue("SW-065", item.Id, $"AlsoRemoves id '{otherId}' is not a Windows-tab entry."));
            }
            else if (!string.Equals(other.RemovalScriptId, item.RemovalScriptId, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new SoftwareIssue("SW-066", item.Id, $"AlsoRemoves id '{otherId}' does not share script '{item.RemovalScriptId}'."));
            }
        }

        // Entries sharing a script must agree on the trigger (boot vs sign-in).
        foreach (var sibling in catalog.WindowsTab.Where(other =>
                     string.Equals(other.RemovalScriptName, item.RemovalScriptName, StringComparison.Ordinal)
                     && !string.Equals(other.Id, item.Id, StringComparison.OrdinalIgnoreCase)))
        {
            if (sibling.RemovalScriptRunsAtStartup != item.RemovalScriptRunsAtStartup)
            {
                issues.Add(new SoftwareIssue("SW-067", item.Id, $"Entries sharing script '{item.RemovalScriptName}' must agree on RemovalScriptRunsAtStartup (differs from '{sibling.Id}')."));
            }
        }
    }

    private static void ValidateCategory(SoftwareItem item, List<SoftwareIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(item.Category))
        {
            issues.Add(new SoftwareIssue("SW-080", item.Id, "Every entry needs a group or category."));
        }
    }

    private static void ValidateSections(SoftwareCatalog catalog, List<SoftwareIssue> issues)
    {
        foreach (var section in new[]
                 {
                     ("Windows apps", catalog.WindowsApps),
                     ("Capabilities", catalog.Capabilities),
                     ("Optional features", catalog.OptionalFeatures),
                     ("External apps", catalog.ExternalApps),
                 })
        {
            if (section.Item2.Count == 0)
            {
                issues.Add(new SoftwareIssue("SW-090", "", $"Section '{section.Item1}' is empty."));
            }
        }

        var expectedKind = new (string Name, IReadOnlyList<SoftwareItem> Items, Func<SoftwareItem, bool> Matches)[]
        {
            ("Windows apps", catalog.WindowsApps, item => item.Kind is SoftwareKind.AppxPackage or SoftwareKind.DesktopApp),
            ("Capabilities", catalog.Capabilities, item => item.Kind == SoftwareKind.Capability),
            ("Optional features", catalog.OptionalFeatures, item => item.Kind == SoftwareKind.OptionalFeature),
            ("External apps", catalog.ExternalApps, item => item.Kind == SoftwareKind.WinGetApp),
        };

        foreach (var (name, items, matches) in expectedKind)
        {
            foreach (var item in items.Where(item => !matches(item)))
            {
                issues.Add(new SoftwareIssue("SW-091", item.Id, $"Entry of kind {item.Kind} is in the wrong section ('{name}')."));
            }
        }
    }
}
