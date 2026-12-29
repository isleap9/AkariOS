namespace AkariOS.Core.Settings;

/// <summary>Current machine facts that decide which catalog settings are available.</summary>
public interface ICatalogRegistryContextProvider
{
    WinBuild CurrentBuild { get; }

    bool HasBattery { get; }

    bool SupportsHybridSleep { get; }
}

public sealed record CatalogRegistryContext(WinBuild Build, bool HasBattery, bool SupportsHybridSleep);

/// <summary>Optional machine check for settings whose availability depends on a powercfg GUID existing.</summary>
public interface ICatalogExistenceFilter
{
    Task<IReadOnlySet<string>> FilterAsync(IReadOnlyList<Setting> candidates, CancellationToken cancellationToken = default);
}

public sealed class PassThroughExistenceFilter : ICatalogExistenceFilter
{
    public static PassThroughExistenceFilter Instance { get; } = new();

    public Task<IReadOnlySet<string>> FilterAsync(IReadOnlyList<Setting> candidates, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlySet<string>>(candidates.Select(setting => setting.Id).ToHashSet(StringComparer.OrdinalIgnoreCase));
}

/// <summary>The current-OS/hardware scoped view of the catalog used by apply and bulk operations.</summary>
public interface ICatalogSettingsRegistry
{
    /// <summary>The full catalog supplied at construction, before machine scoping.</summary>
    IReadOnlyList<Setting> Catalog { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Setting? GetById(string settingId);

    IReadOnlyList<Setting> GetByFeature(string featureId);

    string? GetFeatureIdForSetting(string settingId);

    IReadOnlyDictionary<string, IReadOnlyList<Setting>> GetAll();
}

/// <summary>A detection context that can batch-read shared machine state once before many settings are detected.</summary>
public interface IPrefetchableDetectionContext : IDetectionContext
{
    Task PrefetchAsync(IReadOnlyCollection<Setting> settings, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public interface IDetectionContextFactory
{
    IPrefetchableDetectionContext Create();
}

/// <summary>Result of detecting one setting, including why a null state label is null.</summary>
public sealed record CatalogDetectionResult
{
    public string? StateLabel { get; init; }

    /// <summary>Raw numeric reading for sliders (system units).</summary>
    public int? Value { get; init; }

    public bool Detected { get; init; }

    public SettingDetectionOutcome Outcome { get; init; } = SettingDetectionOutcome.Resolved;

    public bool CatchAll { get; init; }

    public string? OutcomeDetail { get; init; }

    public int? AcValue { get; init; }

    public int? DcValue { get; init; }

    /// <summary>Dynamic options for a keyed selection.</summary>
    public IReadOnlyList<DynamicOption>? Options { get; init; }

    /// <summary>Raw readings keyed by registry value name (or target key); feeds custom-state replay.</summary>
    public IReadOnlyDictionary<string, object?>? Readings { get; init; }
}

/// <summary>UI-facing state of one setting after detection.</summary>
public sealed record SettingStateResult
{
    public bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>The matched state label (or key for keyed selections); null when no state matched.</summary>
    public string? StateLabel { get; init; }

    /// <summary>Selection index, slider value or text value depending on the control kind.</summary>
    public object? CurrentValue { get; init; }

    /// <summary>For two-state controls: the switch position; for others: modified from the Windows default.</summary>
    public bool IsEnabled { get; init; }

    public SettingDetectionOutcome Outcome { get; init; } = SettingDetectionOutcome.Resolved;

    public string? OutcomeDetail { get; init; }

    public bool CatchAll { get; init; }

    public int? AcValue { get; init; }

    public int? DcValue { get; init; }

    public IReadOnlyList<DynamicOption>? DynamicOptions { get; init; }

    public string? DynamicSelection { get; init; }

    public IReadOnlyDictionary<string, object?>? Readings { get; init; }
}

/// <summary>Detects many settings in one batch, isolating each setting's failures.</summary>
public interface ICatalogDetectionService
{
    Task<Dictionary<string, CatalogDetectionResult>> DetectAsync(
        IReadOnlyCollection<Setting> settings,
        CancellationToken cancellationToken = default);
}

/// <summary>Maps detection results into the UI-facing state model.</summary>
public interface ICatalogSettingStateProvider
{
    Task<Dictionary<string, SettingStateResult>> GetStatesAsync(
        IReadOnlyList<Setting> settings,
        CancellationToken cancellationToken = default);
}

/// <summary>Custom orchestration for a complex setting that typed plans cannot express alone.</summary>
public interface ISpecialSettingHandler
{
    /// <summary>True when the handler took ownership of applying the setting.</summary>
    Task<bool> TryApplySpecialSettingAsync(
        string settingId,
        object? value,
        ISettingApplicationService? settingApplicationService = null);
}

public interface ISpecialSettingHandlerRegistry
{
    ISpecialSettingHandler? TryGet(string settingId);
}

/// <summary>Notification published after every apply attempt so listeners re-read actual state.</summary>
public sealed record SettingAppliedEvent(string SettingId, bool Enable, object? Value, bool Succeeded);

public interface ISettingEventBus
{
    event Action<SettingAppliedEvent>? SettingApplied;

    void Publish(SettingAppliedEvent settingApplied);
}

/// <summary>Progress reported by bulk recommended/reset runs.</summary>
public sealed record SettingProgress(
    double Progress,
    string StatusText,
    int Current = 0,
    int Total = 0,
    bool IsComplete = false);

public interface ISettingApplicationService
{
    Task<OperationOutcome> ApplySettingAsync(ApplySettingRequest request);

    Task ApplyRecommendedSettingsForFeatureAsync(string settingId, CancellationToken cancellationToken = default);
}

public interface IRecommendedSettingsApplier
{
    Task<IReadOnlyList<Setting>> ApplyRecommendedToSettingsAsync(
        IReadOnlyList<Setting> settings,
        ISettingApplicationService apply,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Setting>> ApplyRecommendedForFeatureAsync(
        string triggerSettingId,
        ISettingApplicationService apply,
        CancellationToken cancellationToken = default);

    Task ApplyRecommendedSettingsForFeatureAsync(
        string triggerSettingId,
        ISettingApplicationService apply,
        CancellationToken cancellationToken = default);
}

public enum BulkActionKind
{
    ApplyRecommended,
    ResetToDefaults,
}

public interface IBulkSettingsActionService
{
    Task<int> ApplyRecommendedAsync(
        IEnumerable<string> settingIds,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<int> ResetToDefaultsAsync(
        IEnumerable<string> settingIds,
        IProgress<SettingProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAffectedSettingIdsAsync(
        IEnumerable<string> settingIds,
        BulkActionKind actionType,
        CancellationToken cancellationToken = default);
}
