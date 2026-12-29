namespace AkariOS.Core.Settings;

/// <summary>
/// The relationship neighborhood of one setting in a target state: parents that control it, dependents that
/// require it, and the settings whose states have to be read to resolve cascade follow-ons.
/// </summary>
public sealed class RelationshipPlan
{
    private readonly IReadOnlyList<Setting> _catalog;
    private readonly Setting _setting;
    private readonly string _target;
    private readonly IReadOnlyList<Setting> _parents;
    private readonly IReadOnlyList<Setting> _dependents;
    private readonly IReadOnlyList<SettingState> _controlled;

    private RelationshipPlan(
        IReadOnlyList<Setting> catalog,
        Setting setting,
        string target,
        IReadOnlyList<Setting> parents,
        IReadOnlyList<Setting> dependents,
        IReadOnlyList<Setting> reads,
        IReadOnlyList<SettingState> controlled,
        IReadOnlySet<string> requiredIds)
    {
        _catalog = catalog;
        _setting = setting;
        _target = target;
        _parents = parents;
        _dependents = dependents;
        Reads = reads;
        _controlled = controlled;
        RequiredIds = requiredIds;
    }

    public IReadOnlyList<Setting> Reads { get; }

    public IReadOnlySet<string> RequiredIds { get; }

    public static RelationshipPlan For(
        IReadOnlyList<Setting> catalog,
        Setting setting,
        string target,
        Func<string, bool> inScope,
        Func<string, bool>? included = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(inScope);

        var state = setting.StateOf(target);

        var dependents = catalog
            .Where(candidate => candidate.States.Any(candidateState => candidateState.Links.Any(link =>
                link.Kind == LinkKind.Requires
                && link.OtherId == setting.Id
                && link.ReverseCascade
                && !string.Equals(link.RequiredState, target, StringComparison.OrdinalIgnoreCase)))
                && inScope(candidate.Id))
            .ToList();

        // A reverse cascade can change a child of another master, so collect affected parents too.
        var affected = dependents.Select(dependent => dependent.Id).Append(setting.Id).ToHashSet(StringComparer.Ordinal);
        var parents = catalog
            .Where(candidate => candidate.States.Any(candidateState => candidateState.Controls?.Keys.Any(affected.Contains) == true)
                                && inScope(candidate.Id))
            .ToList();

        // A master writes its children as leaves; collect their prerequisites so cross-feature dependencies survive.
        var controlled = new List<SettingState>();
        if (state?.Controls is { } children)
        {
            foreach (var (childId, childLabel) in children)
            {
                if (inScope(childId)
                    && included?.Invoke(childId) != false
                    && catalog.FirstOrDefault(candidate => candidate.Id == childId)?.StateOf(childLabel) is { } childState)
                {
                    controlled.Add(childState);
                }
            }
        }

        var required = new HashSet<string>(StringComparer.Ordinal);
        if (parents.Count == 0 && dependents.Count == 0
            && state?.Links.Any(link => inScope(link.OtherId)) != true
            && controlled.Count == 0)
        {
            return new RelationshipPlan(catalog, setting, target, parents, dependents, [], controlled, required);
        }

        if (state is not null)
        {
            foreach (var link in controlled.Append(state).SelectMany(s => s.Links))
            {
                if (link.Kind == LinkKind.Requires && inScope(link.OtherId))
                {
                    required.Add(link.OtherId);
                }
            }
        }

        var ids = new HashSet<string>(required, StringComparer.Ordinal) { setting.Id };
        foreach (var parent in parents)
        {
            ids.Add(parent.Id);
            foreach (var option in parent.States)
            {
                if (option.Controls is { } controls)
                {
                    ids.UnionWith(controls.Keys.Where(inScope));
                }
            }
        }

        foreach (var dependent in dependents)
        {
            ids.Add(dependent.Id);
        }

        var reads = catalog.Where(candidate => ids.Contains(candidate.Id)).ToList();
        return new RelationshipPlan(catalog, setting, target, parents, dependents, reads, controlled, required);
    }

    public IEnumerable<ApplyAction> Resolve(Func<string, string?> current, WinBuild build)
    {
        if (Reads.Count == 0)
        {
            return [];
        }

        string? StateOf(string id) => id == _setting.Id ? _target : current(id);

        var cascade = RelationshipResolver.ResolveReverseCascade(
            _setting.Id, _target, _dependents, StateOf, build).ToList();
        var changes = cascade.ToDictionary(action => action.SettingId, action => action.StateLabel, StringComparer.Ordinal);

        string? AfterCascade(string id) => changes.TryGetValue(id, out var label) ? label : StateOf(id);

        return _controlled.SelectMany(state => RelationshipResolver.ResolveRequirements(state, StateOf))
            .Where(action => RequiredIds.Contains(action.SettingId))
            .Concat(RelationshipResolver.ResolveForward(_setting, _target, StateOf))
            .Concat(cascade)
            .Concat(changes.Keys.Append(_setting.Id).SelectMany(id =>
                RelationshipResolver.ResolveReverseSync(id, _parents, AfterCascade)))
            .Where(action => action.SettingId != _setting.Id)
            .DistinctBy(action => action.SettingId);
    }
}
