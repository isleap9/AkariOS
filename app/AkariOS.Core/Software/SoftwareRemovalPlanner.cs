namespace AkariOS.Core.Software;

/// <summary>Package identities and markers the removal script builder keys on.</summary>
public static class RemovalScriptMarkers
{
    public const string SpecialAppOneNote = "OneNote";
    public const string PhotosPackage = "Microsoft.Windows.Photos";
    public const string PhotosCompanionPackage = "Microsoft.OneDrive.Photos";
    public const string CopilotPackage = "Microsoft.Copilot";
    public const string OfficeHubPackage = "Microsoft.MicrosoftOfficeHub";
    public const string TeamsPackage = "MSTeams";

    public const string EdgeScriptId = "edge";
    public const string OneDriveScriptId = "onedrive";
    public const string EdgeWebViewItemId = "windows-app-edge-webview";

    /// <summary>Any of these packages being removed triggers the Game Bar protocol redirect in the standard script.</summary>
    public static IReadOnlyList<string> GameBarPackages { get; } =
    [
        "Microsoft.GamingApp",
        "Microsoft.XboxGamingOverlay",
        "Microsoft.XboxGameOverlay",
    ];

    public static bool IsGameBarPackage(string package)
        => GameBarPackages.Contains(package, StringComparer.OrdinalIgnoreCase);

    public static bool IsCopilotTrigger(string package)
        => package.Equals(CopilotPackage, StringComparison.OrdinalIgnoreCase)
           || package.Equals(OfficeHubPackage, StringComparison.OrdinalIgnoreCase);

    public static bool IsOneNotePackage(string package)
        => package.Contains("OneNote", StringComparison.OrdinalIgnoreCase);
}

/// <summary>One entry the removal planner refused, with the policy reason.</summary>
public sealed record BlockedSoftwareItem(SoftwareItem Item, string Reason);

/// <summary>Categorized inputs for AkariOS's standard PowerShell removal script.</summary>
public sealed record StandardRemovalPlan(
    IReadOnlyList<string> Packages,
    IReadOnlyList<string> Capabilities,
    IReadOnlyList<string> OptionalFeatures,
    IReadOnlyList<string> SpecialApps,
    bool IncludeGameBarRedirect,
    bool IncludeCopilot,
    bool IncludePhotos,
    bool IncludeTeamsKill,
    IReadOnlyList<string> ItemIds)
{
    public bool IsEmpty => Packages.Count == 0 && Capabilities.Count == 0 && OptionalFeatures.Count == 0 && SpecialApps.Count == 0;
}

/// <summary>One dedicated removal script run (Edge / OneDrive), covering every selected entry that shares it.</summary>
public sealed record DedicatedRemovalPlan(
    string ScriptId,
    string ScriptName,
    bool RunsAtStartup,
    bool RemoveWebView2,
    IReadOnlyList<string> ItemIds);

/// <summary>The complete plan for removing a set of Windows-tab entries.</summary>
public sealed record SoftwareRemovalPlan(
    IReadOnlyList<SoftwareItem> Accepted,
    IReadOnlyList<BlockedSoftwareItem> Blocked,
    StandardRemovalPlan? Standard,
    IReadOnlyList<DedicatedRemovalPlan> Dedicated)
{
    public bool HasWork => Standard is { IsEmpty: false } || Dedicated.Count > 0;
}

/// <summary>
/// Turns a selection of Windows-tab entries into the work the removal services run: standard script inputs plus one
/// run per dedicated script. Protection policy is enforced here, so a protected entry can never reach a script.
/// </summary>
public static class SoftwareRemovalPlanner
{
    public static SoftwareRemovalPlan Plan(IEnumerable<SoftwareItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var accepted = new List<SoftwareItem>();
        var blocked = new List<BlockedSoftwareItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            if (!seen.Add(item.Id))
            {
                continue;
            }

            if (item.Tab == SoftwareTab.ExternalApps)
            {
                blocked.Add(new BlockedSoftwareItem(item, "External apps are uninstalled through their package manager."));
                continue;
            }

            var decision = SoftwarePolicy.CheckRemoval(item);
            if (!decision.Allowed)
            {
                blocked.Add(new BlockedSoftwareItem(item, decision.Reason ?? "Not allowed by policy."));
                continue;
            }

            accepted.Add(item);
        }

        var packages = new List<string>();
        var capabilities = new List<string>();
        var optionalFeatureNames = new List<string>();
        var specialApps = new List<string>();
        var standardIds = new List<string>();

        foreach (var item in accepted.Where(item => !item.HasDedicatedScript))
        {
            standardIds.Add(item.Id);

            switch (item.Kind)
            {
                case SoftwareKind.Capability:
                    if (!string.IsNullOrEmpty(item.CapabilityName))
                    {
                        AddUnique(capabilities, item.CapabilityName);
                    }

                    break;

                case SoftwareKind.OptionalFeature:
                    if (!string.IsNullOrEmpty(item.OptionalFeatureName))
                    {
                        AddUnique(optionalFeatureNames, item.OptionalFeatureName);
                    }

                    break;

                default:
                    foreach (var package in item.AppxPackageNames)
                    {
                        AddUnique(packages, package);
                        if (RemovalScriptMarkers.IsOneNotePackage(package))
                        {
                            AddUnique(specialApps, RemovalScriptMarkers.SpecialAppOneNote);
                        }
                    }

                    break;
            }
        }

        StandardRemovalPlan? standard = null;
        if (packages.Count + capabilities.Count + optionalFeatureNames.Count + specialApps.Count > 0)
        {
            standard = new StandardRemovalPlan(
                packages,
                capabilities,
                optionalFeatureNames,
                specialApps,
                IncludeGameBarRedirect: packages.Any(RemovalScriptMarkers.IsGameBarPackage),
                IncludeCopilot: packages.Any(RemovalScriptMarkers.IsCopilotTrigger),
                IncludePhotos: packages.Contains(RemovalScriptMarkers.PhotosPackage, StringComparer.OrdinalIgnoreCase),
                IncludeTeamsKill: packages.Contains(RemovalScriptMarkers.TeamsPackage, StringComparer.OrdinalIgnoreCase),
                standardIds);
        }

        var dedicated = accepted
            .Where(item => item.HasDedicatedScript)
            .GroupBy(item => item.RemovalScriptId!, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                return new DedicatedRemovalPlan(
                    group.Key.ToLowerInvariant(),
                    first.RemovalScriptName ?? "",
                    group.Any(item => item.RemovalScriptRunsAtStartup),
                    group.Any(item => string.Equals(item.Id, RemovalScriptMarkers.EdgeWebViewItemId, StringComparison.OrdinalIgnoreCase)),
                    group.Select(item => item.Id).ToList());
            })
            .ToList();

        return new SoftwareRemovalPlan(accepted, blocked, standard, dedicated);
    }

    private static void AddUnique(List<string> list, string value)
    {
        if (!list.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(value);
        }
    }
}
