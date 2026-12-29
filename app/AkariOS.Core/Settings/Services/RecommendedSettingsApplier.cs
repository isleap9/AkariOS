using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>
/// Applies each setting's Recommended value across a list with one powercfg batch and suppressed per-setting
/// restarts; the caller flushes the coalesced restart at the end. Actions and settings without a recommended
/// value are skipped; individual failures are logged and never stop the loop.
/// </summary>
public sealed class RecommendedSettingsApplier : IRecommendedSettingsApplier
{
    private readonly ICatalogSettingsRegistry _registry;
    private readonly ICatalogRegistryContextProvider _context;
    private readonly IPowerCfgApplier _powerCfg;
    private readonly IProcessRestartManager _restarts;
    private readonly IAkariLogService _log;

    public RecommendedSettingsApplier(
        ICatalogSettingsRegistry registry,
        ICatalogRegistryContextProvider context,
        IPowerCfgApplier powerCfg,
        IProcessRestartManager restarts,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _powerCfg = powerCfg ?? throw new ArgumentNullException(nameof(powerCfg));
        _restarts = restarts ?? throw new ArgumentNullException(nameof(restarts));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<IReadOnlyList<Setting>> ApplyRecommendedToSettingsAsync(
        IReadOnlyList<Setting> settings,
        ISettingApplicationService apply,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(apply);

        using var powerBatch = _powerCfg.BeginBatch();
        var appliedForRestart = new List<Setting>(settings.Count);
        var build = _context.CurrentBuild;
        var total = settings.Count;

        using (_restarts.SuppressRestarts())
        {
            for (var i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var setting = settings[i];

                if (setting.Control == ControlKind.Action)
                {
                    continue;
                }

                try
                {
                    progress?.Report(new SettingProgress(
                        total == 0 ? 0 : (double)i / total * 100,
                        $"Applying recommended: {setting.Display.Name}",
                        i + 1,
                        total));

                    var wroteNothing = false;
                    var enable = true;
                    object? value = null;

                    if (TwoState.Is(setting.Control))
                    {
                        if (TwoState.GetRecommended(setting, build) is not bool enableValue)
                        {
                            continue;
                        }

                        enable = enableValue;
                    }
                    else if (setting.Control == ControlKind.Selection)
                    {
                        var powerCfgValue = RecommendedSettingsResolver.BuildPowerCfgApplyValue(setting, useRecommended: true);
                        if (powerCfgValue is not null)
                        {
                            value = powerCfgValue;
                        }
                        else
                        {
                            if (RecommendedSettingsResolver.GetRecommendedIndex(setting) is not int recommendedIndex)
                            {
                                continue;
                            }

                            wroteNothing = RecommendedSettingsResolver.IsNoOpSelection(setting, recommendedIndex);
                            value = recommendedIndex;
                        }
                    }
                    else
                    {
                        if (RecommendedSettingsResolver.BuildNumericApplyValue(setting, useRecommended: true) is not { } valueToApply)
                        {
                            continue;
                        }

                        value = valueToApply;
                    }

                    var outcome = await apply.ApplySettingAsync(new ApplySettingRequest
                    {
                        SettingId = setting.Id,
                        Enable = enable,
                        Value = value,
                        SkipValuePrerequisites = true,
                    }).ConfigureAwait(false);

                    if (!wroteNothing)
                    {
                        appliedForRestart.Add(setting);
                    }

                    if (!outcome.Success)
                    {
                        // SettingApplicationService already logged the partial failure; never claim "Applied
                        // recommended" for a setting that did not fully apply.
                        continue;
                    }

                    _log.Info($"Applied recommended for '{setting.Id}'.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _log.Warning($"Failed to apply recommended for '{setting.Id}': {ex.Message}");
                }
            }
        }

        return appliedForRestart;
    }

    public async Task<IReadOnlyList<Setting>> ApplyRecommendedForFeatureAsync(
        string triggerSettingId,
        ISettingApplicationService apply,
        CancellationToken cancellationToken = default)
    {
        var featureId = _registry.GetFeatureIdForSetting(triggerSettingId)
            ?? throw new InvalidOperationException($"Setting '{triggerSettingId}' has no feature mapping.");
        var settings = _registry.GetByFeature(featureId)
            .Where(setting => !string.Equals(setting.Id, triggerSettingId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        _log.Info($"Applying recommended for feature '{featureId}' ({settings.Count} candidate settings).");
        return await ApplyRecommendedToSettingsAsync(settings, apply, null, cancellationToken).ConfigureAwait(false);
    }

    public async Task ApplyRecommendedSettingsForFeatureAsync(
        string triggerSettingId,
        ISettingApplicationService apply,
        CancellationToken cancellationToken = default)
    {
        var applied = await ApplyRecommendedForFeatureAsync(triggerSettingId, apply, cancellationToken).ConfigureAwait(false);
        await _restarts.FlushCoalescedRestartsAsync(applied).ConfigureAwait(false);
    }
}
