using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Chocolatey support: detection, consented bootstrap (official install script), install / uninstall / upgrade,
/// installed and outdated queries, checksum-retry handling and the legacy KB dependency workaround. Uses
/// choco.exe and powershell.exe through <see cref="IStreamingProcessRunner"/>; tests supply a fake runner.
/// </summary>
public sealed class ChocolateyService : IChocolateyService
{
    private const string IgnoreChecksumsFlag = " --ignore-checksums";
    private static readonly TimeSpan OutdatedCacheLifetime = TimeSpan.FromSeconds(60);
    private readonly IStreamingProcessRunner _runner;
    private readonly IAkariLogService _log;
    private readonly Func<string?> _locator;
    private readonly string _powershellPath;
    private bool? _installed;
    private IReadOnlyDictionary<string, string>? _outdatedCache;
    private DateTimeOffset _outdatedCacheTime;

    public ChocolateyService(IStreamingProcessRunner runner, IAkariLogService log, Func<string?>? locator = null, string? systemRoot = null)
    {
        _runner = runner;
        _log = log;
        _locator = locator ?? DefaultLocate;
        _powershellPath = Path.Combine(systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    public string? ExecutablePath => _locator();

    /// <summary>Standard machine-wide choco.exe location first, then PATH.</summary>
    public static string? DefaultLocate()
    {
        if (File.Exists(ChocolateyArguments.StandardExecutablePath))
        {
            return ChocolateyArguments.StandardExecutablePath;
        }

        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory => Path.Combine(directory.Trim(), "choco.exe"))
            .FirstOrDefault(File.Exists);
    }

    public Task<bool> IsInstalledAsync(bool refresh = false, CancellationToken cancellationToken = default)
    {
        if (!refresh && _installed.HasValue)
        {
            return Task.FromResult(_installed.Value);
        }

        _installed = _locator() is not null;
        return Task.FromResult(_installed.Value);
    }

    public async Task<SoftwareOperationResult> InstallChocolateyAsync(IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        InvalidateOutdatedCache();
        if (await IsInstalledAsync(cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            return SoftwareOperationResult.Ok();
        }

        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            _powershellPath,
            ChocolateyArguments.BootstrapArguments,
            line => progress?.Report(new SoftwareProgress("chocolatey", line.Trim())),
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);
        _installed = null;

        if (result.ExitCode == 0 && _locator() is not null)
        {
            _installed = true;
            return SoftwareOperationResult.Ok();
        }

        var message = ChocolateyParser.DescribeFailure(result.ExitCode, result.StandardOutput, errors.ToString());
        return SoftwareOperationResult.Fail($"Chocolatey could not be installed: {message}");
    }

    public async Task<SoftwareOperationResult> InstallPackageAsync(
        string packageId,
        string displayName,
        InstallArchitecture architecture = InstallArchitecture.Default,
        bool interactive = false,
        Func<Task<bool>>? confirmIgnoreChecksums = null,
        IProgress<SoftwareProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        InvalidateOutdatedCache();
        var choco = _locator();
        if (choco is null)
        {
            return SoftwareOperationResult.Fail("Chocolatey is not installed on this PC.");
        }

        var arguments = ChocolateyArguments.Install(packageId, architecture, interactive);

        var first = await RunInstallAsync(choco, packageId, displayName, arguments, progress, cancellationToken).ConfigureAwait(false);
        if (first.Success)
        {
            return SoftwareOperationResult.Ok(first.AlreadyInstalled ? "Already installed." : "");
        }

        if (first.LegacyKbFailed)
        {
            _log.Info($"Chocolatey package '{packageId}' failed on a legacy KB dependency; registering the KB packages and retrying once.");
            foreach (var kb in ChocolateyArguments.LegacyKbDependencies)
            {
                await _runner.RunAsync(choco, ChocolateyArguments.RegisterLegacyKb(kb), null, null, cancellationToken).ConfigureAwait(false);
            }

            first = await RunInstallAsync(choco, packageId, displayName, arguments, progress, cancellationToken).ConfigureAwait(false);
            if (first.Success)
            {
                return SoftwareOperationResult.Ok(first.AlreadyInstalled ? "Already installed." : "");
            }
        }

        if (first.ChecksumFailed && confirmIgnoreChecksums is not null)
        {
            var allowed = await confirmIgnoreChecksums().ConfigureAwait(false);
            if (allowed)
            {
                _log.Info($"Retrying Chocolatey package '{packageId}' without the checksum check (user approved).");
                var retry = await RunInstallAsync(choco, packageId, displayName, arguments + IgnoreChecksumsFlag, progress, cancellationToken).ConfigureAwait(false);
                if (retry.Success)
                {
                    return SoftwareOperationResult.Ok(retry.AlreadyInstalled ? "Already installed." : "");
                }

                return SoftwareOperationResult.Fail(retry.Message);
            }
        }

        return SoftwareOperationResult.Fail(first.Message);
    }

    public async Task<SoftwareOperationResult> UninstallPackageAsync(string packageId, string displayName, Action<string>? onOutputLine = null, CancellationToken cancellationToken = default)
    {
        InvalidateOutdatedCache();
        var choco = _locator();
        if (choco is null)
        {
            return SoftwareOperationResult.Fail("Chocolatey is not installed on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            choco,
            ChocolateyArguments.Uninstall(packageId),
            line => { output.AppendLine(line); onOutputLine?.Invoke(line); },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);

        return result.ExitCode == 0
            ? SoftwareOperationResult.Ok()
            : SoftwareOperationResult.Fail(ChocolateyParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    public async Task<SoftwareOperationResult> UpgradePackageAsync(string packageId, string displayName, IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        InvalidateOutdatedCache();
        var choco = _locator();
        if (choco is null)
        {
            return SoftwareOperationResult.Fail("Chocolatey is not installed on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            choco,
            ChocolateyArguments.Upgrade(packageId),
            line => { output.AppendLine(line); progress?.Report(new SoftwareProgress(packageId, line.Trim())); },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);

        return result.ExitCode == 0
            ? SoftwareOperationResult.Ok()
            : SoftwareOperationResult.Fail(ChocolateyParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    public async Task<IReadOnlyList<ChocolateyPackage>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default)
    {
        var choco = _locator();
        if (choco is null)
        {
            return [];
        }

        var result = await RunQueryAsync(choco, ChocolateyArguments.List, TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
        return result is null ? [] : ChocolateyParser.ParseList(result);
    }

    public async Task<IReadOnlyDictionary<string, string>?> GetOutdatedAsync(CancellationToken cancellationToken = default)
    {
        var choco = _locator();
        if (choco is null)
        {
            return new Dictionary<string, string>();
        }

        // outdated hits the feed for every installed package, so a short cache keeps page refreshes fast.
        if (_outdatedCache is not null && DateTimeOffset.UtcNow - _outdatedCacheTime < OutdatedCacheLifetime)
        {
            return _outdatedCache;
        }

        var result = await RunQueryAsync(choco, ChocolateyArguments.Outdated, TimeSpan.FromSeconds(90), cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            return null;
        }

        var outdated = ChocolateyParser.ParseOutdated(result);
        _outdatedCache = outdated;
        _outdatedCacheTime = DateTimeOffset.UtcNow;
        return outdated;
    }

    private void InvalidateOutdatedCache()
    {
        _outdatedCache = null;
        _outdatedCacheTime = default;
    }

    private async Task<string?> RunQueryAsync(string choco, string arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            var result = await _runner.RunAsync(choco, arguments, null, null, cts.Token).ConfigureAwait(false);
            if (result.ExitCode is not (0 or 2))
            {
                var detail = FirstNonEmptyLine(result.StandardError) ?? FirstNonEmptyLine(result.StandardOutput);
                _log.Warning(detail is null
                    ? $"Chocolatey query '{arguments}' exited with code {result.ExitCode}."
                    : $"Chocolatey query '{arguments}' exited with code {result.ExitCode}: {detail}");
                return null;
            }

            return result.StandardOutput;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _log.Warning($"Chocolatey query '{arguments}' timed out.");
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"Chocolatey query '{arguments}' failed: {ex.Message}");
            return null;
        }
    }

    private static string? FirstNonEmptyLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.Length == 0)
            {
                continue;
            }

            return line.Length <= 240 ? line : line[..240] + "…";
        }

        return null;
    }

    private async Task<InstallAttempt> RunInstallAsync(string choco, string packageId, string displayName, string arguments, IProgress<SoftwareProgress>? progress, CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        var errors = new StringBuilder();
        var alreadyInstalled = false;
        var checksumFailed = false;
        var legacyKbFailed = false;

        var result = await _runner.RunAsync(
            choco,
            arguments,
            line =>
            {
                output.AppendLine(line);
                progress?.Report(new SoftwareProgress(packageId, line.Trim()));
                if (ChocolateyParser.IsAlreadyInstalled(line, packageId))
                {
                    alreadyInstalled = true;
                }

                if (ChocolateyParser.IsChecksumFailure(line))
                {
                    checksumFailed = true;
                }

                if (ChocolateyParser.HasLegacyKbDependencyFailure(line, packageId))
                {
                    legacyKbFailed = true;
                }
            },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);

        var combined = output + Environment.NewLine + errors;
        checksumFailed |= ChocolateyParser.IsChecksumFailure(combined);
        legacyKbFailed |= ChocolateyParser.HasLegacyKbDependencyFailure(combined, packageId);

        if (result.ExitCode == 0 || alreadyInstalled)
        {
            return new InstallAttempt(true, alreadyInstalled, false, false, "");
        }

        return new InstallAttempt(false, alreadyInstalled, checksumFailed, legacyKbFailed, ChocolateyParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    private sealed record InstallAttempt(bool Success, bool AlreadyInstalled, bool ChecksumFailed, bool LegacyKbFailed, string Message);
}
