using System.Text;
using System.Text.Json;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// WinGet operations through the bundled winget.exe (or the system winget when the bundle is missing). Installed
/// detection uses <c>winget export</c> (ids and versions, cached briefly); install, uninstall, upgrade and
/// update-all stream progress lines. All process access goes through <see cref="IStreamingProcessRunner"/>.
/// </summary>
public sealed class WinGetCliService : IWinGetService
{
    private static readonly TimeSpan InstalledCacheLifetime = TimeSpan.FromSeconds(60);
    private readonly IStreamingProcessRunner _runner;
    private readonly IAkariLogService _log;
    private readonly Func<string?> _locator;
    private readonly Func<DateTimeOffset> _clock;
    private readonly string _tempDirectory;

    private IReadOnlyList<WinGetInstalledPackage>? _installedCache;
    private DateTimeOffset _installedCacheTime;

    public WinGetCliService(IStreamingProcessRunner runner, IAkariLogService log, IUserSession session, Func<string?>? locator = null, Func<DateTimeOffset>? clock = null, string? tempDirectory = null)
    {
        _runner = runner;
        _log = log;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _tempDirectory = tempDirectory ?? Path.GetTempPath();
        _locator = locator ?? (() => LocateWinget(session.LocalAppDataDirectory));
    }

    public string? ExecutablePath => _locator();

    /// <summary>Bundled winget first (next to AkariOS.exe under winget-cli\), then the interactive user's WindowsApps alias.</summary>
    public static string? LocateWinget(string localAppDataDirectory)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "winget-cli", "winget.exe");
        if (File.Exists(bundled))
        {
            return bundled;
        }

        var system = Path.Combine(localAppDataDirectory, "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(system) ? system : null;
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        var path = _locator();
        if (path is null)
        {
            return false;
        }

        try
        {
            var result = await _runner.RunAsync(path, WinGetArguments.CommandVersion, null, null, cancellationToken).ConfigureAwait(false);
            return result.ExitCode == 0;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"WinGet availability check failed: {ex.Message}");
            return false;
        }
    }

    public void InvalidateInstalledCache()
    {
        _installedCache = null;
        _installedCacheTime = default;
    }

    public async Task<IReadOnlyList<WinGetInstalledPackage>> GetInstalledPackagesAsync(bool refresh = false, CancellationToken cancellationToken = default)
    {
        if (!refresh && _installedCache is not null && _clock() - _installedCacheTime < InstalledCacheLifetime)
        {
            return _installedCache;
        }

        var path = _locator();
        if (path is null)
        {
            return _installedCache ?? [];
        }

        var exportFile = Path.Combine(_tempDirectory, $"akarios_winget_export_{Guid.NewGuid():N}.json");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var result = await _runner.RunAsync(path, WinGetArguments.Export(exportFile), null, null, timeout.Token).ConfigureAwait(false);
            if (File.Exists(exportFile))
            {
                var json = await File.ReadAllTextAsync(exportFile, timeout.Token).ConfigureAwait(false);
                var packages = WinGetOutputParser.ParseExport(json);
                if (packages.Count > 0 || result.ExitCode == 0)
                {
                    _installedCache = packages;
                    _installedCacheTime = _clock();
                    return packages;
                }
            }

            _log.Warning($"WinGet export failed with code {result.ExitCode}: {result.StandardError.Trim()}");
            return _installedCache ?? [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _log.Warning("WinGet export timed out.");
            return _installedCache ?? [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"WinGet export failed: {ex.Message}");
            return _installedCache ?? [];
        }
        finally
        {
            try
            {
                if (File.Exists(exportFile))
                {
                    File.Delete(exportFile);
                }
            }
            catch (IOException)
            {
                // Temp file cleanup is best effort.
            }
        }
    }

    public Task<SoftwareOperationResult> InstallAsync(SoftwareItem item, bool useStoreSource, IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var packageId = useStoreSource ? item.MsStoreId : item.PreferredWinGetId;
        if (string.IsNullOrEmpty(packageId))
        {
            return Task.FromResult(SoftwareOperationResult.Fail($"{item.Name} has no WinGet or Store id."));
        }

        var arguments = WinGetArguments.Install(packageId, useStoreSource ? "msstore" : "winget", item.WinGetInstallerOverride, item.Scope, item.Architecture, item.SupportsInteractive);
        return RunPackageOperationAsync(item.Id, arguments, progress, cancellationToken);
    }

    public async Task<SoftwareOperationResult> UninstallAsync(
        string packageId,
        string? source = null,
        InstallScope scope = InstallScope.Default,
        Action<string>? onOutputLine = null,
        Action<WinGetProgress>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var path = _locator();
        if (path is null)
        {
            return SoftwareOperationResult.Fail("WinGet is not available on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var arguments = WinGetArguments.Uninstall(packageId, source, scope);
        var result = await _runner.RunAsync(
            path,
            arguments,
            line =>
            {
                output.AppendLine(line);
                onOutputLine?.Invoke(line);
                onProgress?.Invoke(WinGetOutputParser.ParseProgress(line));
            },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);

        InvalidateInstalledCache();
        if (WinGetExitCodes.IsSuccess(result.ExitCode) || WinGetExitCodes.IsUninstallVerifiable(result.ExitCode))
        {
            return SoftwareOperationResult.Ok();
        }

        return SoftwareOperationResult.Fail(WinGetOutputParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    public async Task<SoftwareOperationResult> UpgradeAsync(string packageId, string? source = null, IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var path = _locator();
        if (path is null)
        {
            return SoftwareOperationResult.Fail("WinGet is not available on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            path,
            WinGetArguments.Upgrade(packageId, source),
            line =>
            {
                output.AppendLine(line);
                var parsed = WinGetOutputParser.ParseProgress(line);
                progress?.Report(new SoftwareProgress(packageId, parsed.Text, parsed.Percent));
            },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);
        InvalidateInstalledCache();

        return WinGetExitCodes.IsSuccess(result.ExitCode)
            ? SoftwareOperationResult.Ok(WinGetExitCodes.MapFailure(result.ExitCode) == WinGetFailureReason.AlreadyHandled ? "Already up to date." : "")
            : SoftwareOperationResult.Fail(WinGetOutputParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    public async Task<SoftwareOperationResult> UpgradeAllAsync(IProgress<SoftwareProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var path = _locator();
        if (path is null)
        {
            return SoftwareOperationResult.Fail("WinGet is not available on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            path,
            WinGetArguments.UpgradeAll(),
            line =>
            {
                output.AppendLine(line);
                var parsed = WinGetOutputParser.ParseProgress(line);
                progress?.Report(new SoftwareProgress("", parsed.Text, parsed.Percent));
            },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);
        InvalidateInstalledCache();

        return WinGetExitCodes.IsSuccess(result.ExitCode) || result.ExitCode == WinGetExitCodes.UpdateNotApplicable
            ? SoftwareOperationResult.Ok()
            : SoftwareOperationResult.Fail(WinGetOutputParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }

    public Task<IReadOnlyList<string>> SearchAsync(string query, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    private async Task<SoftwareOperationResult> RunPackageOperationAsync(string itemId, string arguments, IProgress<SoftwareProgress>? progress, CancellationToken cancellationToken)
    {
        var path = _locator();
        if (path is null)
        {
            return SoftwareOperationResult.Fail("WinGet is not available on this PC.");
        }

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var result = await _runner.RunAsync(
            path,
            arguments,
            line =>
            {
                output.AppendLine(line);
                var parsed = WinGetOutputParser.ParseProgress(line);
                if (parsed.Stage != WinGetStage.Unknown || parsed.Percent is not null)
                {
                    progress?.Report(new SoftwareProgress(itemId, parsed.Text, parsed.Percent));
                }
            },
            line => errors.AppendLine(line),
            cancellationToken).ConfigureAwait(false);
        InvalidateInstalledCache();

        if (WinGetExitCodes.IsSuccess(result.ExitCode))
        {
            var handled = WinGetExitCodes.MapFailure(result.ExitCode) == WinGetFailureReason.AlreadyHandled;
            return SoftwareOperationResult.Ok(handled ? "Already installed or up to date." : "");
        }

        return SoftwareOperationResult.Fail(WinGetOutputParser.DescribeFailure(result.ExitCode, output.ToString(), errors.ToString()));
    }
}
