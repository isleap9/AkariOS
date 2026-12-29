namespace AkariOS.Core.Software;

/// <summary>What kind of thing a software entry describes.</summary>
public enum SoftwareKind
{
    /// <summary>A Store / AppX package identity.</summary>
    AppxPackage,

    /// <summary>A Windows capability removed with DISM (optional component on demand).</summary>
    Capability,

    /// <summary>A Windows optional feature toggled with DISM.</summary>
    OptionalFeature,

    /// <summary>A preinstalled desktop app shown on the Windows apps tab.</summary>
    DesktopApp,

    /// <summary>A curated external app from the WinGet / Chocolatey catalog.</summary>
    WinGetApp,
}

/// <summary>The Software page tab an entry belongs to.</summary>
public enum SoftwareTab
{
    WindowsApps,
    ExternalApps,
}

public enum InstallScope
{
    Default,
    User,
    Machine,
}

public enum InstallArchitecture
{
    Default,
    X64,
    X86,
    Arm64,
}

/// <summary>A warning that only applies on machines where a vendor component exists.</summary>
public sealed record MachineWarning(string RegistryKey, string Message);

/// <summary>
/// One software catalog entry. Immutable, data only. Technical identifiers (package names, capability and feature
/// names, WinGet / Chocolatey / Store ids) are functional data; every name and description is original AkariOS text.
/// </summary>
public sealed record SoftwareItem
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required SoftwareKind Kind { get; init; }

    /// <summary>Group on the Windows apps tab or category on the External apps tab.</summary>
    public string Category { get; init; } = "";

    /// <summary>AppX package identities to detect and remove (also used for detection on external apps).</summary>
    public IReadOnlyList<string> AppxPackageNames { get; init; } = [];

    public string? CapabilityName { get; init; }

    public string? OptionalFeatureName { get; init; }

    /// <summary>Ordered WinGet package ids; the first is preferred.</summary>
    public IReadOnlyList<string> WinGetPackageIds { get; init; } = [];

    public string? MsStoreId { get; init; }

    public string? ChocoPackageId { get; init; }

    /// <summary>Exact WinGet installer switches for packages whose manifest passes unusable ones.</summary>
    public string? WinGetInstallerOverride { get; init; }

    public bool RequiresReboot { get; init; }

    public bool RequiresExplorerRestart { get; init; }

    /// <summary>True only when a working reinstall route exists (Store, WinGet, Chocolatey, DISM).</summary>
    public bool CanBeReinstalled { get; init; } = true;

    /// <summary>Amber instability warning text; null when the entry is safe to remove.</summary>
    public string? InstabilityWarning { get; init; }

    public MachineWarning? MachineWarning { get; init; }

    /// <summary>Built-in dedicated removal script id ("edge", "onedrive"); null for the standard script.</summary>
    public string? RemovalScriptId { get; init; }

    /// <summary>File/task name of the dedicated removal script (for example "EdgeRemoval").</summary>
    public string? RemovalScriptName { get; init; }

    public bool RemovalScriptRunsAtStartup { get; init; }

    /// <summary>Ids of other entries a dedicated script also removes.</summary>
    public IReadOnlyList<string> AlsoRemoves { get; init; } = [];

    public string? RegistrySubKeyName { get; init; }

    public string? RegistryDisplayName { get; init; }

    public IReadOnlyList<string> DetectionPaths { get; init; } = [];

    public IReadOnlyList<string> ProcessesToStop { get; init; } = [];

    public string? WebsiteUrl { get; init; }

    public InstallScope Scope { get; init; } = InstallScope.Default;

    public InstallArchitecture Architecture { get; init; } = InstallArchitecture.Default;

    public bool SupportsInteractive { get; init; }

    /// <summary>Icon pack key; derived from the entry when not set explicitly.</summary>
    public string? IconKey { get; init; }

    public SoftwareTab Tab => Kind == SoftwareKind.WinGetApp ? SoftwareTab.ExternalApps : SoftwareTab.WindowsApps;

    public string? PreferredWinGetId => WinGetPackageIds.Count > 0 ? WinGetPackageIds[0] : null;

    public bool HasDedicatedScript => !string.IsNullOrEmpty(RemovalScriptId);

    /// <summary>True when at least one package-manager or DISM id can be used to (re)install the entry.</summary>
    public bool HasReinstallRoute => Kind switch
    {
        SoftwareKind.Capability => !string.IsNullOrEmpty(CapabilityName),
        SoftwareKind.OptionalFeature => !string.IsNullOrEmpty(OptionalFeatureName),
        _ => !string.IsNullOrEmpty(MsStoreId)
            || WinGetPackageIds.Count > 0
            || !string.IsNullOrEmpty(ChocoPackageId),
    };
}

/// <summary>The complete built-in software catalog.</summary>
public sealed record SoftwareCatalog(
    IReadOnlyList<SoftwareItem> WindowsApps,
    IReadOnlyList<SoftwareItem> Capabilities,
    IReadOnlyList<SoftwareItem> OptionalFeatures,
    IReadOnlyList<SoftwareItem> ExternalApps)
{
    /// <summary>Everything, in tab order.</summary>
    public IEnumerable<SoftwareItem> All => WindowsTab.Concat(ExternalApps);

    /// <summary>Windows apps, capabilities and optional features (the Windows apps tab).</summary>
    public IEnumerable<SoftwareItem> WindowsTab => WindowsApps.Concat(Capabilities).Concat(OptionalFeatures);

    public SoftwareItem? Find(string id)
        => All.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<string> ExternalCategories
        => ExternalApps.Select(item => item.Category).Distinct(StringComparer.Ordinal).ToList();

    public IReadOnlyList<string> WindowsGroups
        => WindowsTab.Select(item => item.Category).Distinct(StringComparer.Ordinal).ToList();

    public static SoftwareCatalog Empty { get; } = new([], [], [], []);
}
