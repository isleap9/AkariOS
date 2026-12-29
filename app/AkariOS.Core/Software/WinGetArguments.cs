using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AkariOS.Core.Software;

/// <summary>WinGet exit codes (from the documented winget-cli return codes) and their interpretation.</summary>
public static class WinGetExitCodes
{
    public const int Ok = 0;
    public const int CancelSignalReceived = unchecked((int)0x8A150005);
    public const int InstallerFailed = unchecked((int)0x8A150006);
    public const int DownloadFailed = unchecked((int)0x8A150008);
    public const int NoApplicableInstallers = unchecked((int)0x8A150010);
    public const int InstallerHashMismatch = unchecked((int)0x8A150011);
    public const int PackageNotFound = unchecked((int)0x8A150014);
    public const int MultiplePackagesFound = unchecked((int)0x8A150016);
    public const int StoreBlockedByPolicy = unchecked((int)0x8A15001B);
    public const int StoreAppBlockedByPolicy = unchecked((int)0x8A15001C);
    public const int UpdateNotApplicable = unchecked((int)0x8A15002B);
    public const int NoUninstallInfoFound = unchecked((int)0x8A15002F);
    public const int ExecUninstallCommandFailed = unchecked((int)0x8A150030);
    public const int BlockedByPolicy = unchecked((int)0x8A15003A);
    public const int PackageAgreementsNotAccepted = unchecked((int)0x8A150041);
    public const int SourceAgreementsNotAccepted = unchecked((int)0x8A150046);
    public const int FailedToOpenAllSources = unchecked((int)0x8A15004B);
    public const int PackageAlreadyInstalled = unchecked((int)0x8A150061);
    public const int ZeroByteInstaller = unchecked((int)0x8A150086);
    public const int NoNetwork = unchecked((int)0x8A150107);
    public const int RebootRequiredToFinish = unchecked((int)0x8A150109);
    public const int RebootInitiated = unchecked((int)0x8A15010B);
    public const int CancelledByUser = unchecked((int)0x8A15010C);
    public const int InstallBlockedByPolicy = unchecked((int)0x8A15010F);
    public const int NoAdminUninstallForUserScope = unchecked((int)0x8A15007D);

    public static bool IsSuccess(int exitCode)
        => exitCode is Ok or RebootRequiredToFinish or RebootInitiated or PackageAlreadyInstalled or UpdateNotApplicable;

    /// <summary>
    /// WinGet wraps any non-zero uninstaller exit into a generic failure even when the uninstall actually worked,
    /// so these codes are decided by checking whether the package is still installed.
    /// </summary>
    public static bool IsUninstallVerifiable(int exitCode)
        => exitCode is ExecUninstallCommandFailed or NoUninstallInfoFound;

    public static WinGetFailureReason MapFailure(int exitCode)
    {
        if (IsSuccess(exitCode))
        {
            return exitCode is PackageAlreadyInstalled or UpdateNotApplicable ? WinGetFailureReason.AlreadyHandled : WinGetFailureReason.None;
        }

        return exitCode switch
        {
            PackageNotFound or MultiplePackagesFound => WinGetFailureReason.PackageNotFound,
            InstallerFailed or InstallerHashMismatch => WinGetFailureReason.InstallerFailed,
            DownloadFailed or ZeroByteInstaller => WinGetFailureReason.Download,
            NoNetwork => WinGetFailureReason.Network,
            BlockedByPolicy or InstallBlockedByPolicy or StoreBlockedByPolicy or StoreAppBlockedByPolicy => WinGetFailureReason.BlockedByPolicy,
            NoAdminUninstallForUserScope => WinGetFailureReason.UserScopeNeedsUnelevatedUninstall,
            NoApplicableInstallers => WinGetFailureReason.NoApplicableInstaller,
            PackageAgreementsNotAccepted or SourceAgreementsNotAccepted => WinGetFailureReason.AgreementsNotAccepted,
            CancelSignalReceived or CancelledByUser => WinGetFailureReason.Cancelled,
            _ => TryGetHttpStatusCode(exitCode, out _) ? WinGetFailureReason.Download : WinGetFailureReason.Other,
        };
    }

    public static bool TryGetHttpStatusCode(int exitCode, out int statusCode)
    {
        var hr = (uint)exitCode;
        var isFailure = (hr & 0x80000000u) != 0;
        var facility = (int)((hr >> 16) & 0x1FFFu);
        var code = (int)(hr & 0xFFFFu);
        if (isFailure && facility == 25 && code is >= 400 and <= 599)
        {
            statusCode = code;
            return true;
        }

        statusCode = 0;
        return false;
    }
}

public enum WinGetFailureReason
{
    None,
    AlreadyHandled,
    Cancelled,
    Network,
    Download,
    PackageNotFound,
    InstallerFailed,
    BlockedByPolicy,
    UserScopeNeedsUnelevatedUninstall,
    NoApplicableInstaller,
    AgreementsNotAccepted,
    Other,
}

/// <summary>Builds WinGet CLI argument strings and quoted values (pure; no process access).</summary>
public static class WinGetArguments
{
    public const string CommandVersion = "--version";

    public static string Install(
        string packageId,
        string? source = null,
        string? installerOverride = null,
        InstallScope scope = InstallScope.Default,
        InstallArchitecture architecture = InstallArchitecture.Default,
        bool interactive = false)
    {
        ValidateToken(packageId, nameof(packageId));
        var mode = interactive ? "--interactive" : "--silent";
        var sb = new StringBuilder()
            .Append("install --id ").Append(packageId).Append(" --exact ").Append(mode)
            .Append(" --accept-package-agreements --accept-source-agreements --force --disable-interactivity");

        if (!string.IsNullOrWhiteSpace(source))
        {
            ValidateToken(source!, nameof(source));
            sb.Append(" --source ").Append(source);
        }

        if (!string.IsNullOrWhiteSpace(installerOverride))
        {
            sb.Append(" --override ").Append(Quote(installerOverride!));
        }

        sb.Append(ScopeFlag(scope));
        sb.Append(architecture switch
        {
            InstallArchitecture.X64 => " --architecture x64",
            InstallArchitecture.X86 => " --architecture x86",
            InstallArchitecture.Arm64 => " --architecture arm64",
            _ => "",
        });
        return sb.ToString();
    }

    public static string Upgrade(string packageId, string? source = null)
    {
        ValidateToken(packageId, nameof(packageId));
        var arguments = $"upgrade --id {packageId} --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";
        return string.IsNullOrWhiteSpace(source) ? arguments : arguments + $" --source {source}";
    }

    public static string UpgradeAll(bool includeUnknown = false)
    {
        var arguments = "upgrade --all --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";
        return includeUnknown ? arguments + " --include-unknown" : arguments;
    }

    public static string Uninstall(string packageId, string? source = null, InstallScope scope = InstallScope.Default)
    {
        ValidateToken(packageId, nameof(packageId));
        var arguments = $"uninstall --id {packageId} --exact --silent --accept-source-agreements --force --disable-interactivity";
        if (!string.IsNullOrWhiteSpace(source))
        {
            ValidateToken(source!, nameof(source));
            arguments += $" --source {source}";
        }

        return arguments + ScopeFlag(scope);
    }

    public static string List(string packageId, string? source = null)
    {
        ValidateToken(packageId, nameof(packageId));
        var arguments = $"list --id {packageId} --exact --accept-source-agreements --disable-interactivity";
        return string.IsNullOrWhiteSpace(source) ? arguments : arguments + $" --source {source}";
    }

    public static string Export(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("An export path is required.", nameof(outputPath));
        }

        return $"export --output {Quote(outputPath)} --accept-source-agreements --disable-interactivity";
    }

    public static string Search(string query)
    {
        var term = (query ?? "").Replace("\"", " ").Trim();
        return $"search {Quote(term)} --source winget --accept-source-agreements --disable-interactivity";
    }

    private static string ScopeFlag(InstallScope scope) => scope switch
    {
        InstallScope.Machine => " --scope machine",
        InstallScope.User => " --scope user",
        _ => "",
    };

    private static string Quote(string value) => "\"" + value.Replace("\"", "'") + "\"";

    private static void ValidateToken(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace) || value.Contains('"'))
        {
            throw new ArgumentException($"'{value}' is not a valid WinGet token.", name);
        }
    }
}

public enum WinGetStage
{
    Unknown,
    Found,
    Downloading,
    Installing,
    Uninstalling,
    Succeeded,
    Failed,
}

/// <summary>One parsed progress update from winget output.</summary>
public sealed record WinGetProgress(WinGetStage Stage, int? Percent, string Text);

/// <summary>Parses WinGet CLI output (export JSON, progress lines and error lines).</summary>
public static class WinGetOutputParser
{
    private static readonly Regex PercentPattern = new(@"(?<!\d)(\d{1,3})%", RegexOptions.Compiled);

    /// <summary>Parses the JSON written by <c>winget export</c> into installed packages (id + version).</summary>
    public static IReadOnlyList<WinGetInstalledPackage> ParseExport(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (!document.RootElement.TryGetProperty("Sources", out var sources) || sources.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<WinGetInstalledPackage>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in sources.EnumerateArray())
            {
                if (!source.TryGetProperty("Packages", out var packages) || packages.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var sourceName = source.TryGetProperty("SourceDetails", out var details)
                                 && details.TryGetProperty("Name", out var nameElement)
                                 && nameElement.ValueKind == JsonValueKind.String
                    ? nameElement.GetString() ?? "winget"
                    : "winget";

                foreach (var package in packages.EnumerateArray())
                {
                    var id = package.TryGetProperty("PackageIdentifier", out var idElement) && idElement.ValueKind == JsonValueKind.String
                        ? idElement.GetString()
                        : null;
                    if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
                    {
                        continue;
                    }

                    var version = package.TryGetProperty("Version", out var versionElement) && versionElement.ValueKind == JsonValueKind.String
                        ? versionElement.GetString()
                        : null;
                    result.Add(new WinGetInstalledPackage(id, id, version, sourceName, null));
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static WinGetProgress ParseProgress(string line)
    {
        var text = (line ?? "").Trim();
        if (text.Length == 0)
        {
            return new WinGetProgress(WinGetStage.Unknown, null, "");
        }

        var match = PercentPattern.Match(text);
        int? percent = match.Success && int.TryParse(match.Groups[1].Value, out var value) && value is >= 0 and <= 100
            ? value
            : null;

        if (text.StartsWith("Found ", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Found, null, text);
        }

        if (text.Contains("Successfully installed", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Successfully uninstalled", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Successfully upgraded", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Successfully", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Succeeded, percent, text);
        }

        if (text.Contains("Failed", StringComparison.OrdinalIgnoreCase) && !text.Contains("0 failed", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Failed, percent, text);
        }

        if (text.Contains("Downloading", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Downloading, percent, text);
        }

        // "Uninstalling" contains "installing", so the uninstall check must come first.
        if (text.Contains("Uninstalling", StringComparison.OrdinalIgnoreCase) || text.Contains("Starting package uninstall", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Uninstalling, percent, text);
        }

        if (text.Contains("Installing", StringComparison.OrdinalIgnoreCase) || text.Contains("Starting package install", StringComparison.OrdinalIgnoreCase))
        {
            return new WinGetProgress(WinGetStage.Installing, percent, text);
        }

        if (percent is not null)
        {
            return new WinGetProgress(WinGetStage.Unknown, percent, text);
        }

        return new WinGetProgress(WinGetStage.Unknown, null, text);
    }

    /// <summary>Finds the most useful diagnostic line (an error line) in winget's combined output.</summary>
    public static string? ExtractDiagnosticLine(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = lines.Length - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (line.StartsWith("Error", StringComparison.OrdinalIgnoreCase)
                || line.Contains("0x8A15", StringComparison.OrdinalIgnoreCase)
                || line.Contains("failed", StringComparison.OrdinalIgnoreCase))
            {
                return line;
            }
        }

        return null;
    }

    /// <summary>Builds a user-facing failure message from the exit code and output (never a bare negative number).</summary>
    public static string DescribeFailure(int exitCode, string? standardOutput, string? standardError)
    {
        if (ExtractDiagnosticLine(standardError) is { } errorLine)
        {
            return errorLine;
        }

        if (ExtractDiagnosticLine(standardOutput) is { } outputLine)
        {
            return outputLine;
        }

        var reason = WinGetExitCodes.MapFailure(exitCode);
        if (WinGetExitCodes.TryGetHttpStatusCode(exitCode, out var status))
        {
            return $"The download server answered with HTTP {status}.";
        }

        return reason switch
        {
            WinGetFailureReason.PackageNotFound => "WinGet could not find a package with that id.",
            WinGetFailureReason.Network => "No network connection is available for WinGet.",
            WinGetFailureReason.Download => "WinGet could not download the installer.",
            WinGetFailureReason.InstallerFailed => "The package's installer reported an error.",
            WinGetFailureReason.BlockedByPolicy => "A policy on this PC blocks WinGet from doing that.",
            WinGetFailureReason.UserScopeNeedsUnelevatedUninstall => "WinGet cannot remove a per-user package from an elevated session; use the program's own uninstaller instead.",
            WinGetFailureReason.NoApplicableInstaller => "The package has no installer for this PC's architecture.",
            WinGetFailureReason.AgreementsNotAccepted => "WinGet package or source agreements were not accepted.",
            WinGetFailureReason.Cancelled => "The operation was cancelled.",
            _ => $"WinGet exited with code 0x{exitCode:X8}.",
        };
    }
}
