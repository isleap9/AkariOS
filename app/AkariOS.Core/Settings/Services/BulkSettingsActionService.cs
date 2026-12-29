using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>
/// Bulk Apply Recommended and Reset to Defaults across a set of settings. Each run writes one receipt batch,
/// batches powercfg commits, suppresses per-setting restarts and flushes one coalesced restart at the end.
/// Actions and settings without a default/recommended value are skipped consistently in the affected-id list.
/// </summary>
public sealed class BulkSettingsActionService : IBulkSettingsActionService
{
    private readonly ICatalogSettingsRegistry _registry;
    private readonly ICatalogRegistryContextProvider _context;
    private readonly ISettingApplicationService _apply;
    private readonly IProcessRestartManager _restarts;
    private readonly IRecommendedSettingsApplier _recommended;
    private readonly IChangeReceiptLog _receipts;
    private readonly IAkariLogService _log;

    public BulkSettingsActionService(
        ICatalogSettingsRegistry registry,
        ICatalogRegistryContextProvider context,
        ISettingApplicationService apply,
        IProcessRestartManager restarts,
        IRecommendedSettingsApplier recommended,
        IChangeReceiptLog receipts,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _restarts = restarts ?? throw new ArgumentNullException(nameof(restarts));
        _recommended = recommended ?? throw new ArgumentNullException(nameof(recommended));
        _receipts = receipts ?? throw new ArgumentNullException(nameof(receipts));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<int> ApplyRecommendedAsync(
        IEnumerable<string> settingIds,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var batch = _receipts.BeginBatch("Apply recommended");
        var settings = ResolveSettings(settingIds);
        var applied = await _recommended
            .ApplyRecommendedToSettingsAsync(settings, _apply, progress, cancellationToken)
            .ConfigureAwait(false);
        await _restarts.FlushCoalescedRestartsAsync(applied).ConfigureAwait(false);
        progress?.Report(new SettingProgress(100, $"Applied {applied.Count} of {settings.Count} settings", IsComplete: true));
        return applied.Count;
    }

    public async Task<int> ResetToDefaultsAsync(
        IEnumerable<string> settingIds,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var batch = _receipts.BeginBatch("Reset to defaults");
        var settings = ResolveSettings(settingIds);
        var build = _context.CurrentBuild;
        var applied = 0;
        var total = settings.Count;
        var appliedForRestart = new List<Setting>(total);

        using (_restarts.SuppressRestarts())
        {
            for (var i = 0; i < total; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var setting = settings[i];
                try
                {
                    progress?.Report(new SettingProgress(
                        total == 0 ? 0 : (double)i / total * 100,
                        $"Resetting to default: {setting.Display.Name}",
                        i + 1,
                        total));

                    var wroteNothing = false;
                    ApplySettingRequest? request = null;

                    if (TwoState.Is(setting.Control))
                    {
                        // Build-aware: resolves the default from its WindowsDefault-roled state on this build.
                        if (TwoState.GetDefault(setting, build) is not bool enableValue)
                        {
                            _log.Info($"Skipping '{setting.Id}': no default two-state value on this build.");
                            continue;
                        }

                        request = new ApplySettingRequest
                        {
                            SettingId = setting.Id,
                            Enable = enableValue,
                            ResetToDefault = true,
                            SkipValuePrerequisites = true,
                        };
                    }
                    else if (setting.Control == ControlKind.Selection)
                    {
                        var powerCfgValue = RecommendedSettingsResolver.BuildPowerCfgApplyValue(setting, useRecommended: false);
                        if (powerCfgValue is not null)
                        {
                            request = new ApplySettingRequest
                            {
                                SettingId = setting.Id,
                                Enable = true,
                                Value = powerCfgValue,
                                ResetToDefault = true,
                                SkipValuePrerequisites = true,
                            };
                        }
                        else if (RecommendedSettingsResolver.GetDefaultIndex(setting, build) is int index)
                        {
                            wroteNothing = RecommendedSettingsResolver.IsNoOpSelection(setting, index);
                            request = new ApplySettingRequest
                            {
                                SettingId = setting.Id,
                                Enable = true,
                                Value = index,
                                ResetToDefault = true,
                                SkipValuePrerequisites = true,
                            };
                        }
                    }
                    else if (setting.Control == ControlKind.Slider)
                    {
                        var valueToApply = RecommendedSettingsResolver.BuildNumericApplyValue(setting, useRecommended: false);
                        request = new ApplySettingRequest
                        {
                            SettingId = setting.Id,
                            Enable = valueToApply is not null,
                            Value = valueToApply,
                            ResetToDefault = true,
                            SkipValuePrerequisites = true,
                        };
                    }

                    if (request is not null)
                    {
                        await _apply.ApplySettingAsync(request).ConfigureAwait(false);
                    }

                    applied++;
                    if (!wroteNothing)
                    {
                        appliedForRestart.Add(setting);
                    }

                    _log.Info($"Reset to default for '{setting.Id}'.");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _log.Warning($"Failed to reset default for '{setting.Id}': {ex.Message}");
                }
            }
        }

        await _restarts.FlushCoalescedRestartsAsync(appliedForRestart).ConfigureAwait(false);
        progress?.Report(new SettingProgress(100, $"Reset {applied} of {total} settings", IsComplete: true));
        return applied;
    }

    public Task<IReadOnlyList<string>> GetAffectedSettingIdsAsync(
        IEnumerable<string> settingIds,
        BulkActionKind actionType,
        CancellationToken cancellationToken = default)
    {
        var settings = ResolveSettings(settingIds);
        var build = _context.CurrentBuild;
        var affected = new List<string>(settings.Count);

        foreach (var setting in settings)
        {
            try
            {
                // Must agree with the apply path: same catalog roles and numeric defaults as the loops.
                var wouldChange = actionType switch
                {
                    BulkActionKind.ApplyRecommended => RecommendedSettingsResolver.HasRecommendedValue(setting, build),
                    BulkActionKind.ResetToDefaults => RecommendedSettingsResolver.HasDefaultValue(setting, build),
                    _ => false,
                };

                if (wouldChange)
                {
                    affected.Add(setting.Id);
                }
            }
            catch (Exception ex)
            {
                _log.Info($"Error checking affected state for '{setting.Id}': {ex.Message}");
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(affected);
    }

    private List<Setting> ResolveSettings(IEnumerable<string> settingIds)
    {
        ArgumentNullException.ThrowIfNull(settingIds);
        var result = new List<Setting>();
        var idSet = settingIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var settingId in idSet)
        {
            try
            {
                var setting = _registry.GetById(settingId);
                if (setting is null)
                {
                    _log.Warning($"Setting '{settingId}' was not found in the registry.");
                    continue;
                }

                // A one-shot Action has no recommended or default state, so bulk operations skip it.
                if (setting.Control == ControlKind.Action)
                {
                    continue;
                }

                result.Add(setting);
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to resolve setting '{settingId}': {ex.Message}");
            }
        }

        return result;
    }
}
