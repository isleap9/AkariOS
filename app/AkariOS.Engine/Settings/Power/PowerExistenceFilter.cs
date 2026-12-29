using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Keeps powercfg-backed settings whose subgroup/setting GUID exists on this PC. Runs once while the catalog
/// registry initializes; a powercfg query error hides the affected setting rather than offering a dead card.
/// </summary>
public sealed class WindowsPowerCfgExistenceFilter : ICatalogExistenceFilter
{
    private readonly IProcessLauncher _launcher;
    private readonly IAkariLogService _log;

    public WindowsPowerCfgExistenceFilter(IProcessLauncher launcher, IAkariLogService log)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<IReadOnlySet<string>> FilterAsync(IReadOnlyList<Setting> candidates, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var passing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var powerCfgPath = Path.Combine(Environment.SystemDirectory, "powercfg.exe");

        foreach (var setting in candidates)
        {
            var power = setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault();
            if (power is null)
            {
                passing.Add(setting.Id);
                continue;
            }

            try
            {
                var result = await _launcher.RunAsync(
                    powerCfgPath,
                    $"/query SCHEME_CURRENT {power.SubgroupGuid} {power.SettingGuid}",
                    null,
                    cancellationToken).ConfigureAwait(false);
                if (result.ExitCode == 0
                    && result.StandardOutput.Contains(power.SettingGuid, StringComparison.OrdinalIgnoreCase))
                {
                    passing.Add(setting.Id);
                }
                else
                {
                    _log.Info($"Power setting '{setting.Id}' is not available on this PC (powercfg exit {result.ExitCode}).");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _log.Warning($"Could not check whether power setting '{setting.Id}' exists: {ex.Message}");
            }
        }

        return passing;
    }
}
