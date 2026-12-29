using System.Text.RegularExpressions;

namespace AkariOS.Core.Software;

public enum UninstallCommandKind
{
    Generic,
    Msi,
    ChromiumSetup,
}

/// <summary>A parsed, shell-free uninstall command (executable + arguments).</summary>
public sealed record UninstallCommand(string FileName, string Arguments, UninstallCommandKind Kind);

/// <summary>
/// Parses and hardens uninstall commands registered in the Uninstall registry. Commands are executed by absolute path
/// with an argument list — never through cmd.exe — so anything that needs a shell is rejected.
/// </summary>
public static class InstallCommandLine
{
    private const string Msiexec = "msiexec.exe";

    private static readonly HashSet<string> CommandHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd", "command", "powershell", "pwsh", "wscript", "cscript", "mshta", "bash", "sh", "explorer", "rundll32", "regsvr32",
    };

    private static readonly Regex GuidPattern = new(@"\{[0-9A-Fa-f\-]{36}\}", RegexOptions.Compiled);
    private static readonly Regex ExeTail = new(@"^(?<file>.*?\.(?:exe|com))(?=\s|$)(?<args>.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly char[] ShellMetacharacters = ['&', '|', ';', '>', '<', '^', '`', '\r', '\n', '%', '\0'];

    /// <summary>True when the command line needs a shell or environment expansion to run safely.</summary>
    public static bool ContainsShellMetacharacters(string? commandLine)
        => !string.IsNullOrEmpty(commandLine) && (commandLine.IndexOfAny(ShellMetacharacters) >= 0 || commandLine.Contains("$(", StringComparison.Ordinal));

    /// <summary>Splits a registered command line into executable and arguments, honouring quotes.</summary>
    public static (string FileName, string Arguments) SplitCommand(string commandLine)
    {
        var text = (commandLine ?? "").Trim();
        if (text.Length == 0)
        {
            return ("", "");
        }

        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            if (end > 1)
            {
                return (text[1..end].Trim(), text[(end + 1)..].Trim());
            }

            return (text.Trim('"'), "");
        }

        var match = ExeTail.Match(text);
        if (match.Success)
        {
            return (match.Groups["file"].Value.Trim(), match.Groups["args"].Value.Trim());
        }

        var space = text.IndexOf(' ');
        return space < 0 ? (text, "") : (text[..space], text[(space + 1)..].Trim());
    }

    /// <summary>
    /// Parses a registered uninstall command and adds allow-listed silent switches. Returns null when the command is
    /// empty, unsafe (shell metacharacters, script files) or not an executable path.
    /// </summary>
    public static UninstallCommand? ParseUninstallString(string? uninstallString)
    {
        if (string.IsNullOrWhiteSpace(uninstallString) || ContainsShellMetacharacters(uninstallString))
        {
            return null;
        }

        var (fileName, arguments) = SplitCommand(uninstallString);
        if (fileName.Length == 0)
        {
            return null;
        }

        var name = fileName.Trim('"');
        var lowerName = name.ToLowerInvariant();
        if (lowerName.EndsWith(".bat", StringComparison.Ordinal) || lowerName.EndsWith(".cmd", StringComparison.Ordinal))
        {
            return null;
        }

        // Command interpreters and script hosts would turn the registered string back into a shell command.
        var stem = Path.GetFileNameWithoutExtension(name);
        if (CommandHosts.Contains(stem))
        {
            return null;
        }

        if (name.Contains("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            return new UninstallCommand(Msiexec, NormalizeMsiArguments(arguments), UninstallCommandKind.Msi);
        }

        if (IsChromiumSetup(name, arguments))
        {
            var hardened = arguments.Contains("--force-uninstall", StringComparison.OrdinalIgnoreCase)
                ? arguments
                : (arguments + " --force-uninstall").Trim();
            return new UninstallCommand(name, hardened, UninstallCommandKind.ChromiumSetup);
        }

        return new UninstallCommand(name, AppendSilentSwitches(name, arguments), UninstallCommandKind.Generic);
    }

    private static string NormalizeMsiArguments(string arguments)
    {
        var guid = GuidPattern.Match(arguments);
        var hasQuiet = arguments.Contains("/quiet", StringComparison.OrdinalIgnoreCase) || arguments.Contains("/qn", StringComparison.OrdinalIgnoreCase);
        var hasNoRestart = arguments.Contains("/norestart", StringComparison.OrdinalIgnoreCase);

        if (guid.Success)
        {
            // A fresh, fully quiet command; whatever switches the vendor registered are replaced.
            return $"/x {guid.Value} /qn /norestart";
        }

        var normalized = arguments;
        if (!hasQuiet)
        {
            normalized += " /qn";
        }

        if (!hasNoRestart)
        {
            normalized += " /norestart";
        }

        return normalized.Trim();
    }

    /// <summary>True for Chromium/Google Update style setup uninstallers.</summary>
    public static bool IsChromiumSetup(string fileName, string arguments)
        => string.Equals(Path.GetFileName(fileName), "setup.exe", StringComparison.OrdinalIgnoreCase)
           && arguments.Contains("--uninstall", StringComparison.OrdinalIgnoreCase);

    /// <summary>Adds silent switches for known installer families when they are not present yet.</summary>
    public static string AppendSilentSwitches(string fileName, string existingArguments)
    {
        var lower = fileName.ToLowerInvariant();
        var args = existingArguments ?? "";

        if (lower.Contains("msiexec", StringComparison.Ordinal))
        {
            return NormalizeMsiArguments(args);
        }

        if (IsChromiumSetup(fileName, args))
        {
            return args.Contains("--force-uninstall", StringComparison.OrdinalIgnoreCase)
                ? args
                : (args + " --force-uninstall").Trim();
        }

        // Inno Setup uninstallers (unins000.exe) and NSIS "Uninstall.exe" take /VERYSILENT /NORESTART when not already silent.
        if (lower.Contains("unins", StringComparison.Ordinal))
        {
            if (!args.Contains("/SILENT", StringComparison.OrdinalIgnoreCase) && !args.Contains("/VERYSILENT", StringComparison.OrdinalIgnoreCase))
            {
                return (args + " /VERYSILENT /NORESTART").Trim();
            }

            return args;
        }

        // A generic "setup.exe" only gets silent switches when it was registered without any arguments. Product-specific
        // uninstallers (OneDriveSetup.exe /uninstall, Edge setup.exe --uninstall) already carry their own switches and
        // reject or ignore extra ones.
        if (!args.Contains("unins", StringComparison.Ordinal) && Path.GetFileName(lower).Contains("setup", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(args))
        {
            return "/VERYSILENT /NORESTART";
        }

        return args;
    }
}
