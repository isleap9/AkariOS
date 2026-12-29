namespace AkariOS.Core.Settings;

/// <summary>Resolves requirement, enable, control and reverse-cascade links between settings.</summary>
public static class RelationshipResolver
{
    public static IReadOnlyList<ApplyAction> ResolveForward(
        Setting setting,
        string targetStateLabel,
        Func<string, string?> currentStateOf)
    {
        var actions = new List<ApplyAction>();
        var targetState = setting.GetState(targetStateLabel);
        if (targetState is null)
        {
            return actions;
        }

        // Every Requires/Enables/Controls declared by the target state fires, including on a Windows default state.
        actions.AddRange(ResolveRequirements(targetState, currentStateOf));

        foreach (var link in targetState.Links.Where(link => link.Kind == LinkKind.Enables))
        {
            actions.Add(new ApplyAction(link.OtherId, link.RequiredState, Force: true));
        }

        if (targetState.Controls is { } controls)
        {
            foreach (var (childId, childState) in controls)
            {
                actions.Add(new ApplyAction(childId, childState));
            }
        }

        return actions;
    }

    public static IEnumerable<ApplyAction> ResolveRequirements(
        SettingState state,
        Func<string, string?> currentStateOf)
        => state.Links
            .Where(link => link.Kind == LinkKind.Requires
                           && !string.Equals(currentStateOf(link.OtherId), link.RequiredState, StringComparison.OrdinalIgnoreCase))
            .Select(link => new ApplyAction(link.OtherId, link.RequiredState, link.Force));

    /// <summary>
    /// Moves dependents whose required state no longer holds onto a safe state: their Windows default when it does
    /// not itself carry the broken requirement, otherwise their off or fallback state.
    /// </summary>
    public static IReadOnlyList<ApplyAction> ResolveReverseCascade(
        string changedSettingId,
        string newStateLabel,
        IReadOnlyList<Setting> allSettings,
        Func<string, string?> currentStateOf,
        WinBuild build)
    {
        var actions = new List<ApplyAction>();

        foreach (var dependent in allSettings)
        {
            var currentLabel = currentStateOf(dependent.Id);
            var currentState = dependent.StateOf(currentLabel);
            if (currentState is null || !HasBrokenReverseCascade(currentState, changedSettingId, newStateLabel))
            {
                continue;
            }

            var defaultState = dependent.States.FirstOrDefault(state => state.HasRole(RoleKind.WindowsDefault, build));
            if (defaultState is not null
                && !defaultState.IsDetectOnly
                && !HasBrokenReverseCascade(defaultState, changedSettingId, newStateLabel))
            {
                if (currentLabel != defaultState.Label)
                {
                    actions.Add(new ApplyAction(dependent.Id, defaultState.Label, IsReset: true));
                }

                continue;
            }

            var safeState = FindSafeDeactivationState(dependent, changedSettingId, newStateLabel);
            if (safeState is not null && currentLabel != safeState.Label)
            {
                actions.Add(new ApplyAction(dependent.Id, safeState.Label));
            }
        }

        return actions;
    }

    /// <summary>
    /// Snaps a parent to the first state whose Controls are all satisfied, otherwise to its neutral state (one
    /// with no Controls). A parent already in the resulting state is left alone.
    /// </summary>
    public static IReadOnlyList<ApplyAction> ResolveReverseSync(
        string changedChildId,
        IReadOnlyList<Setting> allSettings,
        Func<string, string?> currentStateOf)
    {
        var actions = new List<ApplyAction>();

        foreach (var parent in allSettings)
        {
            var controlsChild = parent.States.Any(state => state.Controls?.ContainsKey(changedChildId) == true);
            if (!controlsChild)
            {
                continue;
            }

            var target = (parent.States.FirstOrDefault(state => state.Controls is { Count: > 0 }
                    && state.Controls.All(pair => currentStateOf(pair.Key) == pair.Value))
                ?? parent.States.FirstOrDefault(state => state.Controls is null or { Count: 0 }))?.Label;

            if (target is not null && currentStateOf(parent.Id) != target)
            {
                actions.Add(new ApplyAction(parent.Id, target));
            }
        }

        return actions;
    }

    private static bool HasBrokenReverseCascade(SettingState state, string changedSettingId, string newStateLabel)
        => state.Links.Any(link =>
            link.Kind == LinkKind.Requires
            && link.OtherId == changedSettingId
            && link.ReverseCascade
            && !string.Equals(link.RequiredState, newStateLabel, StringComparison.OrdinalIgnoreCase));

    private static SettingState? FindSafeDeactivationState(Setting dependent, string changedSettingId, string newStateLabel)
    {
        bool IsSafe(SettingState state)
            => !state.IsDetectOnly && !HasBrokenReverseCascade(state, changedSettingId, newStateLabel);

        if (TwoState.Is(dependent.Control))
        {
            var offState = dependent.StateOf(TwoState.OffLabel(dependent.Control));
            if (offState is not null && IsSafe(offState))
            {
                return offState;
            }
        }

        return dependent.States.FirstOrDefault(state => state.IsFallback && IsSafe(state))
            ?? dependent.States.FirstOrDefault(IsSafe);
    }
}
