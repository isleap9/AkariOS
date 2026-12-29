using System.Diagnostics;
using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>
/// The single apply pipeline: capture the before-state for the receipt, hand off to a special handler when one
/// owns the setting, otherwise execute the typed plan (sync ops then async effects), run restarts/broadcasts when
/// anything changed, resolve catalog relationships as leaf applies, publish a setting-applied event and write a
/// receipt. Partial failures keep the report and still notify listeners so the UI re-reads actual state.
/// </summary>
public sealed class SettingApplicationService : ISettingApplicationService
{
    private const int SummaryKeyLimit = 120;

    private readonly ICatalogSettingsRegistry _registry;
    private readonly ISpecialSettingHandlerRegistry _specialHandlers;
    private readonly IAkariLogService _log;
    private readonly ISettingEventBus _events;
    private readonly IRecommendedSettingsApplier _recommended;
    private readonly IProcessRestartManager _restarts;
    private readonly IChangeReceiptLog _receipts;
    private readonly IHardwareProbe _hardware;
    private readonly IStateWriter _stateWriter;
    private readonly IAsyncEffectRunner _asyncEffects;
    private readonly ICatalogDetectionService _detection;
    private readonly ICatalogSettingStateProvider _states;
    private readonly IConfigImportState _importState;
    private readonly ICatalogRegistryContextProvider _context;
    private readonly IOptionProviderRegistry? _optionProviders;

    public SettingApplicationService(
        ICatalogSettingsRegistry registry,
        ISpecialSettingHandlerRegistry specialHandlers,
        IAkariLogService log,
        ISettingEventBus events,
        IRecommendedSettingsApplier recommended,
        IProcessRestartManager restarts,
        IChangeReceiptLog receipts,
        IHardwareProbe hardware,
        IStateWriter stateWriter,
        IAsyncEffectRunner asyncEffects,
        ICatalogDetectionService detection,
        ICatalogSettingStateProvider states,
        IConfigImportState importState,
        ICatalogRegistryContextProvider context,
        IOptionProviderRegistry? optionProviders = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _specialHandlers = specialHandlers ?? throw new ArgumentNullException(nameof(specialHandlers));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _recommended = recommended ?? throw new ArgumentNullException(nameof(recommended));
        _restarts = restarts ?? throw new ArgumentNullException(nameof(restarts));
        _receipts = receipts ?? throw new ArgumentNullException(nameof(receipts));
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _stateWriter = stateWriter ?? throw new ArgumentNullException(nameof(stateWriter));
        _asyncEffects = asyncEffects ?? throw new ArgumentNullException(nameof(asyncEffects));
        _detection = detection ?? throw new ArgumentNullException(nameof(detection));
        _states = states ?? throw new ArgumentNullException(nameof(states));
        _importState = importState ?? throw new ArgumentNullException(nameof(importState));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _optionProviders = optionProviders;
    }

    public async Task<OperationOutcome> ApplySettingAsync(ApplySettingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stopwatch = Stopwatch.StartNew();
        var valueDisplay = request.Value is IReadOnlyDictionary<string, object?> dictionary
            ? $"Dictionary[{string.Join(", ", dictionary.Select(pair => $"{pair.Key}:{pair.Value}"))}]"
            : request.Value?.ToString() ?? "null";
        _log.Info($"Applying setting '{request.SettingId}' - Enable: {request.Enable}, Value: {valueDisplay}.");

        var setting = _registry.GetById(request.SettingId)
            ?? throw new ArgumentException($"Setting '{request.SettingId}' not found in the registry.", nameof(request));
        var settingId = setting.Id;

        // Capture the before-state display before any follow-on applies run.
        string? beforeDisplay = null;
        IReadOnlyList<DynamicOption>? keyedOptions = null;
        if (setting.Control != ControlKind.Action)
        {
            var hasBattery = _hardware.HasBattery() ?? true;
            try
            {
                var state = request.BeforeState;
                if (state is null)
                {
                    var states = await _states.GetStatesAsync([setting]).ConfigureAwait(false);
                    states.TryGetValue(settingId, out state);
                }

                if (state is { Success: true })
                {
                    beforeDisplay = SettingDisplayFormatter.FormatBefore(setting, state, hasBattery);
                    keyedOptions = state.DynamicOptions;
                }
            }
            catch (Exception ex)
            {
                _log.Info($"Before-state read for receipts failed for '{settingId}': {ex.Message}");
            }
        }

        var specialHandler = _specialHandlers.TryGet(settingId);
        if (specialHandler is not null
            && await specialHandler.TryApplySpecialSettingAsync(settingId, request.Value ?? (TwoState.Is(setting.Control) || setting.Control == ControlKind.Action ? request.Enable : null), this).ConfigureAwait(false))
        {
            await _restarts.HandleProcessAndServiceRestartsAsync(setting).ConfigureAwait(false);
            _events.Publish(new SettingAppliedEvent(settingId, request.Enable, request.Value, true));
            _log.Info($"Successfully applied setting '{settingId}' via its special handler in {stopwatch.ElapsedMilliseconds}ms.");
            LogChangeHistory(setting, settingId, request.Enable, request.Value, beforeDisplay, keyedOptions);
            return OperationOutcome.Succeeded();
        }

        var recommendedAppliedInline = request.ApplyRecommended && setting.Control == ControlKind.Action;
        OperationOutcome operationResult;

        using (_restarts.CoalesceBroadcasts())
        {
            if (recommendedAppliedInline)
            {
                var toRestart = new List<Setting>();
                using (_restarts.SuppressRestarts())
                {
                    operationResult = await ApplyOperationsAsync(setting, request.Enable, request.Value, request.ResetToDefault).ConfigureAwait(false);
                    toRestart.Add(setting);

                    var recommendedApplied = await _recommended
                        .ApplyRecommendedForFeatureAsync(settingId, this)
                        .ConfigureAwait(false);
                    toRestart.AddRange(recommendedApplied);
                }

                await _restarts.FlushCoalescedRestartsAsync(toRestart).ConfigureAwait(false);
            }
            else
            {
                operationResult = await ApplyOperationsAsync(setting, request.Enable, request.Value, request.ResetToDefault).ConfigureAwait(false);
            }

            if (!request.SkipValuePrerequisites)
            {
                var targetLabel = ResolveTargetLabel(setting, request.Enable, request.Value, request.ResetToDefault, CurrentBuild());
                await ApplyCatalogRelationshipsAsync(setting, targetLabel).ConfigureAwait(false);
            }
        }

        // Always notify listeners, even on partial failure, so the UI re-reads actual state.
        _events.Publish(new SettingAppliedEvent(settingId, request.Enable, request.Value, operationResult.Success));

        // Import checkbox: a plain setting that succeeded also applies its feature's recommended settings.
        if (specialHandler is null && request.CheckboxResult && !recommendedAppliedInline && operationResult.Success)
        {
            try
            {
                await ApplyRecommendedSettingsForFeatureAsync(settingId).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to apply some recommended settings for '{settingId}' after its confirmation checkbox: {ex.Message}");
            }
        }

        if (!operationResult.Success)
        {
            _log.Warning($"Setting '{settingId}' partially failed: {operationResult.Message}");
            return operationResult;
        }

        _log.Info($"Successfully applied setting '{settingId}' in {stopwatch.ElapsedMilliseconds}ms.");
        LogChangeHistory(setting, settingId, request.Enable, request.Value, beforeDisplay, keyedOptions);
        return OperationOutcome.Succeeded();
    }

    public Task ApplyRecommendedSettingsForFeatureAsync(string settingId, CancellationToken cancellationToken = default)
        => _recommended.ApplyRecommendedSettingsForFeatureAsync(settingId, this, cancellationToken);

    private WinBuild CurrentBuild() => _context.CurrentBuild;

    private async Task<OperationOutcome> ApplyOperationsAsync(Setting setting, bool enable, object? value, bool resetToDefault)
    {
        // The live build filters target build ranges so OS-split settings never apply both variants.
        var plan = ApplyRequestResolver.Resolve(setting, enable, value, resetToDefault, CurrentBuild(), _optionProviders);
        if (plan is null)
        {
            if (setting.Control == ControlKind.KeyedSelection && value is string keyedOption)
            {
                // A keyed option from another PC may not exist on this machine's option list.
                var unavailable = $"Option '{ForSummary(keyedOption)}' is not available on this PC and was not applied.";
                _log.Warning(unavailable);
                if (_importState.IsActive)
                {
                    _importState.ReportNotApplied($"{setting.Display.Name}: {unavailable}");
                }

                return OperationOutcome.Failed(unavailable);
            }

            var nullPlanMessage = $"No apply plan resolved for '{setting.Id}' (enable={enable}, resetToDefault={resetToDefault}); unsupported request shape.";
            _log.Warning(nullPlanMessage);
            return OperationOutcome.Failed(nullPlanMessage);
        }

        var applyPlan = ApplyPlan.From(plan);
        var result = ApplyExecutor.Execute(applyPlan, _stateWriter);

        // Awaited before the restarts so script writes are in place when Explorer or a service restarts.
        var deferredFailures = await _asyncEffects.RunAllAsync(applyPlan.AsyncEffects).ConfigureAwait(false);

        // A setting whose every write failed changed nothing and therefore asks for no restart either.
        if (result.Failed + deferredFailures.Count < applyPlan.Total)
        {
            await _restarts.HandleProcessAndServiceRestartsAsync(setting).ConfigureAwait(false);
        }

        if (result.AllSucceeded && deferredFailures.Count == 0)
        {
            return OperationOutcome.Succeeded();
        }

        var allFailures = deferredFailures.Count == 0
            ? result.Failures
            : result.Failures.Concat(deferredFailures).ToList();
        var message = $"{result.Failed + deferredFailures.Count}/{applyPlan.Total} apply operation(s) failed for '{setting.Id}': {string.Join("; ", allFailures)}";
        _log.Warning(message);
        return OperationOutcome.Failed(message);
    }

    // An option key comes from a config file, so it is unbounded and can carry line breaks that would forge
    // extra lines in a plain-text import summary.
    private static string ForSummary(string key)
    {
        var flat = key.ReplaceLineEndings(" ");
        return flat.Length <= SummaryKeyLimit ? flat : flat[..SummaryKeyLimit];
    }

    private string? ResolveTargetLabel(Setting setting, bool enable, object? value, bool resetToDefault, WinBuild build)
    {
        if (resetToDefault)
        {
            return setting.States.FirstOrDefault(state => state.HasRole(RoleKind.WindowsDefault, build))?.Label;
        }

        if (TwoState.Is(setting.Control))
        {
            return TwoState.Label(setting.Control, enable);
        }

        // Option index maps directly to States order; other selection shapes skip relationship resolution.
        if (setting.Control == ControlKind.Selection && value is int index && index >= 0 && index < setting.States.Count)
        {
            return setting.States[index].Label;
        }

        return null;
    }

    // Each follow-on is applied as a LEAF so it triggers no further cascade; sharing the resolved plan and
    // skipping the setting itself prevents loops.
    private async Task ApplyCatalogRelationshipsAsync(Setting setting, string? targetLabel)
    {
        if (targetLabel is null)
        {
            return;
        }

        var plan = RelationshipPlan.For(
            _registry.Catalog,
            setting,
            targetLabel,
            id => _registry.GetById(id) is not null);
        var scope = plan.Reads;
        if (scope.Count == 0)
        {
            _log.Info($"Relationship scope for '{setting.Id}': 0 related settings; detection skipped.");
            return;
        }

        Dictionary<string, CatalogDetectionResult> detected;
        var detectStopwatch = Stopwatch.StartNew();
        try
        {
            detected = await _detection.DetectAsync(scope).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.Warning($"Catalog relationship detection failed for '{setting.Id}' after {detectStopwatch.ElapsedMilliseconds}ms: {ex.Message}");
            return;
        }

        _log.Info($"Relationship scope for '{setting.Id}': {scope.Count} related settings, detected in {detectStopwatch.ElapsedMilliseconds}ms.");

        string? CurrentStateOf(string id)
        {
            if (!detected.TryGetValue(id, out var result) || result.StateLabel is null || _registry.GetById(id) is not { } other)
            {
                return null;
            }

            return other.StateOf(result.StateLabel)?.Label;
        }

        foreach (var action in plan.Resolve(CurrentStateOf, CurrentBuild()))
        {
            var request = ToRequest(action.SettingId, action.StateLabel, action.IsReset);
            if (request is null)
            {
                continue;
            }

            try
            {
                await ApplySettingAsync(request).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Warning($"Relationship apply of '{action.SettingId}' (-> {action.StateLabel}) for '{setting.Id}' failed: {ex.Message}");
            }
        }
    }

    // A follow-on is always a leaf. Null (logged) when the target is unavailable or has no state with that label.
    private ApplySettingRequest? ToRequest(string targetId, string label, bool isReset)
    {
        var target = _registry.GetById(targetId);
        if (target is null)
        {
            _log.Info($"Relationship target '{targetId}' is outside this machine's scope; skipping.");
            return null;
        }

        if (TwoState.Is(target.Control))
        {
            return new ApplySettingRequest
            {
                SettingId = targetId,
                Enable = string.Equals(label, TwoState.OnLabel(target.Control), StringComparison.OrdinalIgnoreCase),
                Value = null,
                SkipValuePrerequisites = true,
                ResetToDefault = isReset,
            };
        }

        var index = -1;
        for (var i = 0; i < target.States.Count; i++)
        {
            if (string.Equals(target.States[i].Label, label, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            _log.Warning($"Relationship target '{targetId}' has no state labelled '{label}'; skipping.");
            return null;
        }

        return new ApplySettingRequest
        {
            SettingId = targetId,
            Enable = true,
            Value = index,
            SkipValuePrerequisites = true,
            ResetToDefault = isReset,
        };
    }

    private void LogChangeHistory(
        Setting setting,
        string settingId,
        bool enable,
        object? value,
        string? beforeDisplay,
        IReadOnlyList<DynamicOption>? keyedOptions)
    {
        try
        {
            var name = setting.Display.Name;
            var group = setting.Display.GroupName;

            if (setting.Control == ControlKind.Action)
            {
                _receipts.LogSettingAction(name, group);
                return;
            }

            var hasBattery = _hardware.HasBattery() ?? true;
            var after = SettingDisplayFormatter.FormatState(setting, enable, value, hasBattery, keyedOptions);
            var before = beforeDisplay ?? "Custom";
            if (before == after)
            {
                return; // Not a change: no receipt entry.
            }

            _receipts.LogSettingChange(name, group, before, after);
        }
        catch (Exception ex)
        {
            _log.Warning($"Change-receipt logging failed for '{settingId}': {ex.Message}");
        }
    }
}
