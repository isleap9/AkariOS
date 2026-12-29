namespace AkariOS.Core.Software;

/// <summary>Outcome of the policy check for removing one software entry.</summary>
public sealed record SoftwarePolicyDecision(bool Allowed, string? Reason)
{
    public static SoftwarePolicyDecision Allow { get; } = new(true, null);

    public static SoftwarePolicyDecision Deny(string reason) => new(false, reason);
}

/// <summary>
/// Protection rules for the software manager. Enforced in Core so no UI or adapter can bypass them: shell components,
/// the Store, App Installer (WinGet) and the shared runtime/framework packages must never be removed.
/// </summary>
public static class SoftwarePolicy
{
    /// <summary>Minimum description length enforced by the software catalog validator.</summary>
    public const int MinimumDescriptionLength = 60;

    /// <summary>Generic instability warning shown on cards and in the removal review dialog.</summary>
    public const string InstabilityWarningText =
        "Removing this may affect Windows features or other apps. Reinstalling it later may not restore everything it touched.";

    /// <summary>AppX identities that may never be removed.</summary>
    public static IReadOnlySet<string> NeverRemoveAppx { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Shell, Start, search and settings surfaces
        "Microsoft.Windows.ShellExperienceHost",
        "Microsoft.Windows.StartMenuExperienceHost",
        "Microsoft.Windows.Search",
        "MicrosoftWindows.Client.CBS",
        "MicrosoftWindows.Client.Core",
        "windows.immersivecontrolpanel",
        "Microsoft.LockApp",
        "MicrosoftWindows.SecureAssessment",
        "Microsoft.Windows.SecureAssessmentBrowser",
        "Microsoft.AAD.BrokerPlugin",
        "Microsoft.AccountsControl",
        "Microsoft.CredDialogHost",
        "Microsoft.Windows.OOBENetworkCaptivePortal",
        "Microsoft.Windows.OOBENetworkConnectionFlow",

        // Store and package-management stack (needed to reinstall anything)
        "Microsoft.WindowsStore",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.StorePurchaseApp",
        "Microsoft.Services.Store.Engagement",
        "Microsoft.Windows.Apprep.ChxApp",
    };

    /// <summary>AppX identity prefixes that may never be removed (runtime and framework packages).</summary>
    public static IReadOnlyList<string> NeverRemoveAppxPrefixes { get; } =
    [
        "Microsoft.WindowsAppRuntime.",
        "Microsoft.VCLibs.",
        "Microsoft.UI.Xaml.",
        "Microsoft.NET.Native.",
        "Microsoft.Services.Store.",
        "Microsoft.WindowsAppRuntime",
        "MicrosoftWinAppRuntime.",
    ];

    /// <summary>Capability name prefixes that may never be removed (base language and PowerShell pieces).</summary>
    public static IReadOnlyList<string> NeverRemoveCapabilityPrefixes { get; } =
    [
        "Language.",
        "Tools.",
    ];

    /// <summary>Optional features that may never be disabled.</summary>
    public static IReadOnlySet<string> NeverRemoveOptionalFeatures { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ServerCore",
    };

    /// <summary>True when an AppX identity is on the never-remove list or matches a protected prefix.</summary>
    public static bool IsProtectedAppx(string packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            return false;
        }

        if (NeverRemoveAppx.Contains(packageName))
        {
            return true;
        }

        foreach (var prefix in NeverRemoveAppxPrefixes)
        {
            if (packageName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsProtectedCapability(string capabilityName)
    {
        if (string.IsNullOrWhiteSpace(capabilityName))
        {
            return false;
        }

        foreach (var prefix in NeverRemoveCapabilityPrefixes)
        {
            if (capabilityName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsProtectedOptionalFeature(string featureName)
        => !string.IsNullOrWhiteSpace(featureName) && NeverRemoveOptionalFeatures.Contains(featureName);

    /// <summary>
    /// Decides whether one catalog entry may be removed. Applies to every Windows-tab entry (external apps are
    /// managed through their package manager). Any protected identity blocks the whole entry.
    /// </summary>
    public static SoftwarePolicyDecision CheckRemoval(SoftwareItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Tab == SoftwareTab.ExternalApps)
        {
            return SoftwarePolicyDecision.Deny("External apps are uninstalled through their package manager, not removed as Windows components.");
        }

        if (item.Kind == SoftwareKind.WinGetApp)
        {
            return SoftwarePolicyDecision.Deny("This entry is not a Windows component.");
        }

        foreach (var package in item.AppxPackageNames)
        {
            if (IsProtectedAppx(package))
            {
                return SoftwarePolicyDecision.Deny($"'{item.Name}' contains a protected Windows component ({package}) and cannot be removed.");
            }
        }

        if (!string.IsNullOrEmpty(item.CapabilityName) && IsProtectedCapability(item.CapabilityName))
        {
            return SoftwarePolicyDecision.Deny($"'{item.Name}' is a protected Windows capability and cannot be removed.");
        }

        if (!string.IsNullOrEmpty(item.OptionalFeatureName) && IsProtectedOptionalFeature(item.OptionalFeatureName))
        {
            return SoftwarePolicyDecision.Deny($"'{item.Name}' is a protected Windows feature and cannot be disabled.");
        }

        return SoftwarePolicyDecision.Allow;
    }

    public static bool CanRemove(SoftwareItem item) => CheckRemoval(item).Allowed;
}
