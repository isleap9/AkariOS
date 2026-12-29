using AkariOS.Core.Abstractions;
using System.Text.RegularExpressions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Imports registry content with reg.exe. When the process runs elevated as a different user, HKCU sections are
/// redirected to the interactive user's hive so the import never lands in the administrator's profile.
/// </summary>
public sealed class RegImportService : IRegImportService
{
    private static readonly Regex HkcuHeaderPattern = new(
        @"^(\s*\[-?)HKEY_CURRENT_USER\\",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly IProcessLauncher _launcher;
    private readonly IInteractiveUserIdentity _identity;
    private readonly IAkariLogService _log;
    private readonly string _tempDirectory;
    private readonly string _regExePath;

    public RegImportService(
        IProcessLauncher launcher,
        IInteractiveUserIdentity identity,
        IAkariLogService log,
        string? tempDirectory = null,
        string? regExePath = null)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _tempDirectory = tempDirectory ?? Path.GetTempPath();
        _regExePath = regExePath ?? Path.Combine(Environment.SystemDirectory, "reg.exe");
    }

    public async Task RunRegImportAsync(string regContent, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(regContent))
        {
            return;
        }

        var content = regContent;
        if (_identity.IsOtsElevation && !string.IsNullOrWhiteSpace(_identity.Sid))
        {
            var sid = _identity.Sid;
            content = HkcuHeaderPattern.Replace(content, match => $"{match.Groups[1].Value}HKEY_USERS\\{sid}\\");
        }

        var tempFile = Path.Combine(_tempDirectory, $"akarios_{Guid.NewGuid():N}.reg");
        try
        {
            await File.WriteAllTextAsync(tempFile, content, cancellationToken).ConfigureAwait(false);
            var result = await _launcher.RunAsync(_regExePath, $"import \"{tempFile}\"", null, cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"reg import failed (exit {result.ExitCode}): {result.StandardError.Trim()}");
            }

            _log.Info("Registry import completed.");
        }
        finally
        {
            try
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Warning($"Could not delete temporary registry import file '{tempFile}': {ex.Message}");
            }
        }
    }
}
