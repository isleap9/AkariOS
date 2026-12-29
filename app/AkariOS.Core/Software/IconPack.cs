namespace AkariOS.Core.Software;

/// <summary>
/// Settings for the remote AkariOS icon pack (see docs/design/software-manager.md Â§10). The pack lives in the
/// AkariOS-owned repository <c>isleap9/package-icons</c> (served through jsDelivr):
/// <c>icons/external/&lt;package id lower-case&gt;.png</c> and <c>icons/windows/&lt;identity lower-case&gt;.png</c>.
/// When the repository also publishes a <c>manifest.json</c>
/// (<c>{ "icons": { "&lt;path&gt;": { "sha256": "&lt;hex&gt;" } } }</c>) every icon is verified against its SHA-256;
/// while the manifest is absent icons are still fetched, size-capped and checked to decode as an image, with the hash
/// check simply unavailable (logged once).
/// </summary>
public static class IconPack
{
    /// <summary>Base URL of the AkariOS icon pack, ending with a slash.</summary>
    public const string BaseUrl = "https://cdn.jsdelivr.net/gh/isleap9/package-icons@main/";

    /// <summary>Relative path of the manifest inside the pack (optional until published).</summary>
    public const string ManifestPath = "manifest.json";

    /// <summary>Relative path prefix of icon files inside the pack.</summary>
    public const string IconsPrefix = "icons/";

    public static bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl);

    public static string ManifestUrl => BaseUrl + ManifestPath;

    public static string IconUrl(string relativePath)
        => BaseUrl + relativePath.TrimStart('/');

    /// <summary>Maximum accepted icon file size (10 MB).</summary>
    public const long MaxIconBytes = 10L * 1024 * 1024;

    /// <summary>Per-request timeout for manifest and icon downloads.</summary>
    public static TimeSpan FetchTimeout { get; } = TimeSpan.FromSeconds(8);
}

