using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Paths;

/// <summary>
/// All writable AkariOS data paths for the interactive user. Construction is pure; directories
/// are only created when <see cref="EnsureDirectoriesCreated"/> is called by the live app.
/// </summary>
public sealed class AkariNativePaths
{
    public const string ProductFolderName = "AkariOS";

    public AkariNativePaths(string localAppDataDirectory)
    {
        if (string.IsNullOrWhiteSpace(localAppDataDirectory))
        {
            throw new ArgumentException("A LocalAppData directory is required.", nameof(localAppDataDirectory));
        }

        RootDirectory = Path.GetFullPath(Path.Combine(localAppDataDirectory, ProductFolderName));
        SettingsFilePath = Path.Combine(RootDirectory, "settings.json");
        LogsDirectory = Path.Combine(RootDirectory, "logs");
        ReceiptLogFilePath = Path.Combine(RootDirectory, "change-history.txt");
        ExportsDirectory = Path.Combine(RootDirectory, "exports");
        SoftwareDirectory = Path.Combine(RootDirectory, "software");
        SoftwareScriptsDirectory = Path.Combine(SoftwareDirectory, "scripts");
        IconsDirectory = Path.Combine(RootDirectory, "icons");
        ProfilesDirectory = Path.Combine(RootDirectory, "profiles");
    }

    public string RootDirectory { get; }
    public string SettingsFilePath { get; }
    public string LogsDirectory { get; }

    /// <summary>Append-only plain-text change receipt log shown by the History page.</summary>
    public string ReceiptLogFilePath { get; }

    public string ExportsDirectory { get; }

    /// <summary>Software manager state (keep-removed scripts and bookkeeping).</summary>
    public string SoftwareDirectory { get; }

    /// <summary>Removal scripts kept for the sign-in / boot tasks (BloatRemoval.ps1, EdgeRemoval.ps1, OneDriveRemoval.ps1).</summary>
    public string SoftwareScriptsDirectory { get; }

    /// <summary>Cached software icons (installed logos and downloaded icon-pack files).</summary>
    public string IconsDirectory { get; }

    /// <summary>Saved user profiles.</summary>
    public string ProfilesDirectory { get; }

    public static AkariNativePaths FromSession(IUserSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new AkariNativePaths(session.LocalAppDataDirectory);
    }

    public void EnsureDirectoriesCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ExportsDirectory);
        Directory.CreateDirectory(SoftwareDirectory);
        Directory.CreateDirectory(SoftwareScriptsDirectory);
        Directory.CreateDirectory(IconsDirectory);
        Directory.CreateDirectory(ProfilesDirectory);
    }
}
