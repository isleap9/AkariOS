using AkariOS.Core.Abstractions;
using System.Text;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Runs Windows PowerShell scripts for script effects. In-memory scripts use an encoded command (bounded by the
/// Windows command-line limit); scripts from disk use -File with an encoded-command retry when execution policy
/// blocks the file. The process layer is injected so argument construction and failure handling are testable.
/// </summary>
public sealed class WindowsPowerShellRunner : IPowerShellRunner
{
    // Base64 of UTF-16LE is ~4 characters per 2 bytes; the Windows command line caps near 32K characters.
    private const int MaxEncodedScriptBytes = 24_000;
    private const int MaxEncodedFileFallbackChars = 28_000;

    private readonly IProcessLauncher _launcher;
    private readonly IAkariLogService _log;
    private readonly string _powerShellPath;
    private readonly string _tempDirectory;

    public WindowsPowerShellRunner(
        IProcessLauncher launcher,
        IAkariLogService log,
        string? powerShellPath = null,
        string? tempDirectory = null)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _powerShellPath = powerShellPath ?? Path.Combine(
            Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        _tempDirectory = tempDirectory ?? Path.GetTempPath();
    }

    public async Task<string> RunScriptInMemoryAsync(string script, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(script))
        {
            throw new ArgumentException("Script cannot be null or empty.", nameof(script));
        }

        var scriptBytes = Encoding.Unicode.GetBytes(script);
        if (scriptBytes.Length > MaxEncodedScriptBytes)
        {
            throw new ArgumentException(
                $"Script is {scriptBytes.Length} bytes (UTF-16); -EncodedCommand supports up to {MaxEncodedScriptBytes}. Use RunScriptAsync for larger scripts.",
                nameof(script));
        }

        var arguments = "-ExecutionPolicy Bypass -NoProfile -EncodedCommand " + Convert.ToBase64String(scriptBytes);
        var result = await _launcher.RunAsync(_powerShellPath, arguments, standardInput: null, cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0 && result.StandardError.Length > 0)
        {
            throw new InvalidOperationException(
                $"In-memory PowerShell script failed (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return result.StandardOutput;
    }

    public async Task<string> RunScriptAsync(string script, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(script))
        {
            throw new ArgumentException("Script cannot be null or empty.", nameof(script));
        }

        var tempFile = Path.Combine(_tempDirectory, $"akarios_{Guid.NewGuid():N}.ps1");
        try
        {
            await File.WriteAllTextAsync(tempFile, script, cancellationToken).ConfigureAwait(false);
            return await RunScriptFileAsync(tempFile, string.Empty, cancellationToken).ConfigureAwait(false);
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
                _log.Warning($"Could not delete temporary PowerShell script '{tempFile}': {ex.Message}");
            }
        }
    }

    public async Task<string> RunScriptFileAsync(string scriptPath, string arguments = "", CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(scriptPath))
        {
            throw new ArgumentException("Script path cannot be null or empty.", nameof(scriptPath));
        }

        if (!File.Exists(scriptPath))
        {
            throw new FileNotFoundException($"PowerShell script file not found: {scriptPath}", scriptPath);
        }

        var launchArguments = string.IsNullOrEmpty(arguments)
            ? $"-ExecutionPolicy Bypass -NoProfile -File \"{scriptPath}\""
            : $"-ExecutionPolicy Bypass -NoProfile -File \"{scriptPath}\" {arguments}";
        var result = await _launcher.RunAsync(_powerShellPath, launchArguments, null, cancellationToken).ConfigureAwait(false);

        if (result.ExitCode == 0 || result.StandardError.Length == 0)
        {
            return result.StandardOutput;
        }

        if (!IsExecutionPolicyError(result.StandardError) || !string.IsNullOrEmpty(arguments))
        {
            throw new InvalidOperationException(
                $"PowerShell execution failed (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        var scriptContent = await File.ReadAllTextAsync(scriptPath, cancellationToken).ConfigureAwait(false);
        if (scriptContent.Length > MaxEncodedFileFallbackChars)
        {
            throw new InvalidOperationException(
                $"Execution policy blocked the script and it is too large ({scriptContent.Length} chars) for the -EncodedCommand fallback.\n{result.StandardError}");
        }

        _log.Warning("Execution policy blocked the script file; retrying with -EncodedCommand.");
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(scriptContent));
        var retry = await _launcher.RunAsync(
            _powerShellPath,
            "-ExecutionPolicy Bypass -NoProfile -EncodedCommand " + encoded,
            null,
            cancellationToken).ConfigureAwait(false);

        if (retry.ExitCode == 0 || retry.StandardError.Length == 0)
        {
            return retry.StandardOutput;
        }

        throw new InvalidOperationException(
            $"Execution policy blocked the script and the -EncodedCommand fallback also failed (exit code {retry.ExitCode}):\n{retry.StandardError}");
    }

    public static bool IsExecutionPolicyError(string errorOutput)
        => errorOutput.Contains("running scripts is disabled", StringComparison.OrdinalIgnoreCase)
           || errorOutput.Contains("AuthorizationManager check failed", StringComparison.OrdinalIgnoreCase)
           || errorOutput.Contains("is not digitally signed", StringComparison.OrdinalIgnoreCase);
}
