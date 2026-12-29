using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>
/// Curated external apps (WinGet / Store / Chocolatey) in AkariOS's own categories and wording.
/// Technical ids are functional data; every description is original.
/// </summary>
internal static partial class ExternalAppsCatalog
{
    public static IReadOnlyList<SoftwareItem> All { get; } =
    [
        .. GetBrowsers(),
        .. GetDocuments(),
        .. GetCommunication(),
        .. GetCloudStorage(),
        .. GetMultimedia(),
        .. GetImaging(),
        .. GetDesktopTweaks(),
        .. GetGaming(),
        .. GetCompression(),
        .. GetFilesAndDisks(),
        .. GetRemoteAccess(),
        .. GetDiscTools(),
        .. GetEverydayUtilities(),
        .. GetSecurityPrivacy(),
        .. GetDeveloperTools(),
        .. GetRuntimes(),
    ];

    public static IReadOnlyList<string> Categories { get; } =
    [
        "Web Browsers",
        "Documents & Office",
        "Chat, Mail & Calendar",
        "Cloud Storage & Backup",
        "Music, Video & Streaming",
        "Photos & Design",
        "Desktop Tweaks",
        "Games & Launchers",
        "Archivers",
        "Files, Disks & Drives",
        "Remote Desktop & Access",
        "Disc Tools",
        "Everyday Utilities",
        "Security & Privacy",
        "Developer Tools",
        "Runtimes & Redistributables",
    ];
}
