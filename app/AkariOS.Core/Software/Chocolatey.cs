namespace AkariOS.Core.Software;

/// <summary>Chocolatey executable location, command-line builders and the official bootstrap command.</summary>
public static class ChocolateyArguments
{
    /// <summary>Standard machine-wide install location of the Chocolatey CLI.</summary>
    public const string StandardExecutablePath = @"C:\ProgramData\chocolatey\bin\choco.exe";

    /// <summary>Official Chocolatey install script URL (downloaded only after explicit user consent).</summary>
    public const string BootstrapScriptUrl = "https://community.chocolatey.org/install.ps1";

    public const string List = "list -r";
    public const string Outdated = "outdated -r --ignore-unfound";
    public const string IgnoreChecksumsFlag = " --ignore-checksums";

    /// <summary>Settings for the official bootstrap script run through powershell.exe (argument list, no cmd shell).</summary>
    public static string BootstrapArguments { get; } =
        "-NoProfile -ExecutionPolicy Bypass -Command \"[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor 3072; " +
        "iex ((New-Object Net.WebClient).DownloadString('" + BootstrapScriptUrl + "'))\"";

    /// <summary>Pre-Windows-10 KB packages that some older Chocolatey packages still depend on; they fail on Windows 10/11.</summary>
    public static IReadOnlyList<string> LegacyKbDependencies { get; } =
    [
        "KB2919442",
        "KB2919355",
        "KB2999226",
        "KB3035131",
        "KB3033929",
    ];

    public static string Install(string packageId, InstallArchitecture architecture = InstallArchitecture.Default, bool interactive = false)
    {
        ValidateId(packageId);
        var arguments = $"install {packageId} -y --no-progress";
        if (architecture == InstallArchitecture.X86)
        {
            arguments += " --forcex86";
        }

        if (interactive)
        {
            arguments += " --not-silent";
        }

        return arguments;
    }

    public static string Upgrade(string packageId)
    {
        ValidateId(packageId);
        return $"upgrade {packageId} -y --no-progress";
    }

    public static string Uninstall(string packageId)
    {
        ValidateId(packageId);
        return $"uninstall {packageId} -y --no-progress";
    }

    public static string Search(string query, int pageSize = 30)
    {
        var term = System.Text.RegularExpressions.Regex.Replace((query ?? "").Replace("\"", " ").Replace("'", " "), @"\s+", " ").Trim();
        var size = Math.Clamp(pageSize, 1, 100);
        return $"search \"{term}\" -r --page-size={size}";
    }

    public static string RegisterLegacyKb(string kb)
    {
        ValidateId(kb);
        return $"install {kb} -y --skip-powershell --ignore-dependencies --no-progress";
    }

    private static void ValidateId(string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId) || packageId.Any(char.IsWhiteSpace) || packageId.Contains('"'))
        {
            throw new ArgumentException($"'{packageId}' is not a valid Chocolatey package id.", nameof(packageId));
        }
    }
}

/// <summary>One Chocolatey package row (id + version).</summary>
public sealed record ChocolateyPackage(string Id, string Version);

/// <summary>Parsers for Chocolatey CLI output.</summary>
public static class ChocolateyParser
{
    /// <summary>Parses <c>choco list -r</c> output (<c>id|version</c> lines).</summary>
    public static IReadOnlyList<ChocolateyPackage> ParseList(string? output)
    {
        var packages = new List<ChocolateyPackage>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in Lines(output))
        {
            var parts = line.Split('|');
            if (parts.Length >= 2 && parts[0].Length > 0 && seen.Add(parts[0]))
            {
                packages.Add(new ChocolateyPackage(parts[0].Trim(), parts[1].Trim()));
            }
        }

        return packages;
    }

    /// <summary>Parses <c>choco search -r</c> output into package ids.</summary>
    public static IReadOnlyList<string> ParseSearchIds(string? output)
    {
        var ids = new List<string>();
        foreach (var line in Lines(output))
        {
            var parts = line.Split('|');
            if (parts.Length >= 2 && parts[0].Length > 0)
            {
                ids.Add(parts[0].Trim());
            }
        }

        return ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Parses <c>choco outdated -r --ignore-unfound</c> output (<c>id|installed|available|pinned</c>). Only a strictly
    /// newer, non-pinned available version counts as an update.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseOutdated(string? output)
    {
        var outdated = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in Lines(output))
        {
            var parts = line.Split('|');
            if (parts.Length >= 4 && parts[0].Length > 0 && parts[2].Length > 0
                && !string.Equals(parts[3], "true", StringComparison.OrdinalIgnoreCase)
                && SoftwareVersion.IsUpdate(parts[2], parts[1]))
            {
                outdated[parts[0].Trim()] = parts[2].Trim();
            }
        }

        return outdated;
    }

    /// <summary>True when Chocolatey output reports a package checksum mismatch.</summary>
    public static bool IsChecksumFailure(string? output)
        => !string.IsNullOrEmpty(output)
           && output.Contains("checksum", StringComparison.OrdinalIgnoreCase)
           && (output.Contains("mismatch", StringComparison.OrdinalIgnoreCase) || output.Contains("not match", StringComparison.OrdinalIgnoreCase));

    /// <summary>True when a legacy KB dependency package failed to install.</summary>
    public static bool HasLegacyKbDependencyFailure(string? output, string requestedPackageId)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return false;
        }

        foreach (var kb in ChocolateyArguments.LegacyKbDependencies)
        {
            if (string.Equals(kb, requestedPackageId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (output.Contains($"The install of {kb} was NOT successful", StringComparison.OrdinalIgnoreCase)
                || (output.Contains("Error while running '", StringComparison.OrdinalIgnoreCase)
                    && output.Contains("ChocolateyInstall.ps1", StringComparison.OrdinalIgnoreCase)
                    && (output.Contains($"\\{kb}\\", StringComparison.OrdinalIgnoreCase) || output.Contains($"/{kb}/", StringComparison.OrdinalIgnoreCase))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the output line says the requested package itself is already installed.</summary>
    public static bool IsAlreadyInstalled(string? output, string requestedPackageId)
    {
        if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(requestedPackageId))
        {
            return false;
        }

        foreach (var line in Lines(output))
        {
            if (!line.Contains("already installed", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var trimmed = line.Trim();
            var index = trimmed.IndexOf(requestedPackageId, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                continue;
            }

            var startsAtZero = index == 0 || (index == 1 && trimmed[0] is '\'' or '"');
            if (!startsAtZero)
            {
                continue;
            }

            var end = index + requestedPackageId.Length;
            if (end >= trimmed.Length || char.IsWhiteSpace(trimmed[end]) || trimmed[end] is '\'' or '"')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Best failure line from Chocolatey output.</summary>
    public static string DescribeFailure(int exitCode, string? standardOutput, string? standardError)
    {
        foreach (var text in new[] { standardError, standardOutput })
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            var lines = Lines(text).ToList();
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                var line = lines[i];
                if (line.Contains("ERROR", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("not successful", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("checksum", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("failed", StringComparison.OrdinalIgnoreCase))
                {
                    return line.Length > 400 ? line[..400] : line;
                }
            }
        }

        return $"Chocolatey exited with code {exitCode}.";
    }

    private static IEnumerable<string> Lines(string? output)
        => (output ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Length > 0 && !line.StartsWith("-", StringComparison.Ordinal));
}
