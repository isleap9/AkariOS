using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>Compact constructors shared by the built-in software lists. Data only; no OS access.</summary>
public static class SW
{
    /// <summary>A Windows app entry backed by one or more AppX package identities.</summary>
    public static SoftwareItem W(
        string id,
        string name,
        string description,
        string group,
        string[] appx,
        string? store = null,
        string? winget = null,
        string? choco = null,
        bool reinstallable = true,
        bool reboot = false,
        bool explorer = false,
        string? warning = null,
        string? scriptId = null,
        string? scriptName = null,
        bool scriptAtStartup = false,
        string[]? alsoRemoves = null,
        string? registrySubKey = null,
        string? registryDisplayName = null,
        string[]? detectionPaths = null,
        string? machineWarningKey = null,
        string? machineWarningText = null)
        => new()
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = SoftwareKind.AppxPackage,
            Category = group,
            AppxPackageNames = appx,
            MsStoreId = store,
            WinGetPackageIds = winget is null ? [] : [winget],
            ChocoPackageId = choco,
            CanBeReinstalled = reinstallable,
            RequiresReboot = reboot,
            RequiresExplorerRestart = explorer,
            InstabilityWarning = warning,
            RemovalScriptId = scriptId,
            RemovalScriptName = scriptName,
            RemovalScriptRunsAtStartup = scriptAtStartup,
            AlsoRemoves = alsoRemoves ?? [],
            RegistrySubKeyName = registrySubKey,
            RegistryDisplayName = registryDisplayName,
            DetectionPaths = detectionPaths ?? [],
            MachineWarning = machineWarningKey is null || machineWarningText is null
                ? null
                : new MachineWarning(machineWarningKey, machineWarningText),
        };

    /// <summary>A preinstalled desktop app shown on the Windows apps tab.</summary>
    public static SoftwareItem D(
        string id,
        string name,
        string description,
        string group,
        string[]? appx = null,
        string? store = null,
        string? winget = null,
        string? choco = null,
        bool reinstallable = true,
        bool reboot = false,
        bool explorer = false,
        string? warning = null,
        string? scriptId = null,
        string? scriptName = null,
        bool scriptAtStartup = false,
        string[]? alsoRemoves = null,
        string? registrySubKey = null,
        string? registryDisplayName = null,
        string[]? detectionPaths = null)
        => new()
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = SoftwareKind.DesktopApp,
            Category = group,
            AppxPackageNames = appx ?? [],
            MsStoreId = store,
            WinGetPackageIds = winget is null ? [] : [winget],
            ChocoPackageId = choco,
            CanBeReinstalled = reinstallable,
            RequiresReboot = reboot,
            RequiresExplorerRestart = explorer,
            InstabilityWarning = warning,
            RemovalScriptId = scriptId,
            RemovalScriptName = scriptName,
            RemovalScriptRunsAtStartup = scriptAtStartup,
            AlsoRemoves = alsoRemoves ?? [],
            RegistrySubKeyName = registrySubKey,
            RegistryDisplayName = registryDisplayName,
            DetectionPaths = detectionPaths ?? [],
        };

    /// <summary>A Windows capability removed with DISM.</summary>
    public static SoftwareItem Cap(
        string id,
        string name,
        string description,
        string group,
        string capability,
        bool reinstallable = true,
        bool reboot = false)
        => new()
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = SoftwareKind.Capability,
            Category = group,
            CapabilityName = capability,
            CanBeReinstalled = reinstallable,
            RequiresReboot = reboot,
        };

    /// <summary>A Windows optional feature toggled with DISM.</summary>
    public static SoftwareItem Feat(
        string id,
        string name,
        string description,
        string group,
        string feature,
        bool reboot = true)
        => new()
        {
            Id = id,
            Name = name,
            Description = description,
            Kind = SoftwareKind.OptionalFeature,
            Category = group,
            OptionalFeatureName = feature,
            RequiresReboot = reboot,
        };

    /// <summary>A curated external app (WinGet / Store / Chocolatey).</summary>
    public static SoftwareItem X(
        string slug,
        string name,
        string description,
        string category,
        string? winget = null,
        string[]? wingetIds = null,
        string? choco = null,
        string? store = null,
        string[]? appx = null,
        string? website = null,
        string? registrySubKey = null,
        string? registryDisplayName = null,
        string[]? detectionPaths = null,
        string? installerOverride = null)
        => new()
        {
            Id = SoftwareCatalogValidator.PrefixExternal + slug,
            Name = name,
            Description = description,
            Kind = SoftwareKind.WinGetApp,
            Category = category,
            WinGetPackageIds = wingetIds ?? (winget is null ? [] : [winget]),
            ChocoPackageId = choco,
            MsStoreId = store,
            AppxPackageNames = appx ?? [],
            WebsiteUrl = website,
            RegistrySubKeyName = registrySubKey,
            RegistryDisplayName = registryDisplayName,
            DetectionPaths = detectionPaths ?? [],
            WinGetInstallerOverride = installerOverride,
        };
}
