using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>Fixed machine context for a catalog registry; used by the live Engine context and by tests.</summary>
public sealed class FixedCatalogRegistryContext : ICatalogRegistryContextProvider
{
    public FixedCatalogRegistryContext(WinBuild build, bool hasBattery = true, bool supportsHybridSleep = false)
        : this(new CatalogRegistryContext(build, hasBattery, supportsHybridSleep))
    {
    }

    public FixedCatalogRegistryContext(CatalogRegistryContext context) => Context = context;

    public CatalogRegistryContext Context { get; }

    public WinBuild CurrentBuild => Context.Build;

    public bool HasBattery => Context.HasBattery;

    public bool SupportsHybridSleep => Context.SupportsHybridSleep;
}

/// <summary>
/// Machine-scoped view of the catalog: a setting is a member when its build range, hardware requirements and
/// optional existence check pass on this machine. Membership is a pure query over the captured context.
/// </summary>
public sealed class CatalogSettingsRegistry : ICatalogSettingsRegistry
{
    private readonly ICatalogRegistryContextProvider _contextProvider;
    private readonly ICatalogExistenceFilter _existenceFilter;
    private readonly IAkariLogService _log;
    private readonly Dictionary<string, Setting> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _featureById = new(StringComparer.OrdinalIgnoreCase);
    private CatalogRegistryContext _context = new(new WinBuild(0), false, false);
    private HashSet<string> _existencePassed = new(StringComparer.OrdinalIgnoreCase);
    private bool _initialized;

    public CatalogSettingsRegistry(
        IReadOnlyList<Setting> catalog,
        ICatalogRegistryContextProvider contextProvider,
        ICatalogExistenceFilter? existenceFilter = null,
        IAkariLogService? log = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Catalog = catalog;
        _contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
        _existenceFilter = existenceFilter ?? PassThroughExistenceFilter.Instance;
        _log = log ?? NullLog.Instance;

        foreach (var setting in catalog)
        {
            _byId.TryAdd(setting.Id, setting);
            if (!string.IsNullOrEmpty(setting.Category))
            {
                _featureById.TryAdd(setting.Id, setting.Category);
            }
        }
    }

    public IReadOnlyList<Setting> Catalog { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        _context = new CatalogRegistryContext(
            _contextProvider.CurrentBuild,
            _contextProvider.HasBattery,
            _contextProvider.SupportsHybridSleep);

        var candidates = Catalog
            .Where(setting => PassesHardware(setting.Availability, _context) && setting.Availability.ValidatesExistence)
            .ToList();
        _existencePassed = candidates.Count > 0
            ? (await _existenceFilter.FilterAsync(candidates, cancellationToken).ConfigureAwait(false))
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        _initialized = true;
    }

    public Setting? GetById(string settingId)
    {
        EnsureInitialized();
        return _byId.TryGetValue(settingId, out var setting) && IsMember(setting) ? setting : null;
    }

    public IReadOnlyList<Setting> GetByFeature(string featureId)
    {
        EnsureInitialized();
        return Catalog
            .Where(setting => string.Equals(setting.Category, featureId, StringComparison.OrdinalIgnoreCase) && IsMember(setting))
            .ToList();
    }

    public string? GetFeatureIdForSetting(string settingId)
    {
        EnsureInitialized();
        return _featureById.GetValueOrDefault(settingId);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<Setting>> GetAll()
    {
        EnsureInitialized();
        var lists = new Dictionary<string, List<Setting>>(StringComparer.OrdinalIgnoreCase);
        foreach (var setting in Catalog)
        {
            if (string.IsNullOrEmpty(setting.Category))
            {
                continue;
            }

            if (!lists.TryGetValue(setting.Category, out var list))
            {
                list = [];
                lists[setting.Category] = list;
            }

            if (IsMember(setting))
            {
                list.Add(setting);
            }
        }

        return lists.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<Setting>)pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("CatalogSettingsRegistry is not initialized. Call InitializeAsync first.");
        }
    }

    private bool IsMember(Setting setting)
    {
        return setting.Availability.Allows(_context.Build)
               && PassesHardware(setting.Availability, _context)
               && (!setting.Availability.ValidatesExistence || _existencePassed.Contains(setting.Id));
    }

    private static bool PassesHardware(Availability availability, CatalogRegistryContext context)
    {
        foreach (var requirement in availability.Hardware)
        {
            var satisfied = requirement switch
            {
                HardwareRequirement.Battery => context.HasBattery,
                HardwareRequirement.HybridSleepCapable => context.SupportsHybridSleep,
                _ => false,
            };

            if (!satisfied)
            {
                return false;
            }
        }

        return true;
    }
}
