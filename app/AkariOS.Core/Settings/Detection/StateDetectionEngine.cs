namespace AkariOS.Core.Settings;

/// <summary>
/// Picks the first state whose every live declaration is satisfied by the readings. A fallback state answers when
/// nothing else matches; otherwise the result is Custom (null).
/// </summary>
public static class StateDetectionEngine
{
    public static string? Detect(
        IReadOnlyList<SettingState> states,
        IStateReadings readings,
        IReadOnlyCollection<string>? activeTargetKeys = null)
        => Match(states, readings, activeTargetKeys).Label;

    public static (string? Label, bool CatchAll) Match(
        IReadOnlyList<SettingState> states,
        IStateReadings readings,
        IReadOnlyCollection<string>? activeTargetKeys = null)
    {
        SettingState? fallback = null;

        foreach (var state in states)
        {
            if (state.IsFallback)
            {
                fallback = state;
            }

            var anyChecked = false;
            var allMatch = true;
            foreach (var (targetKey, expected) in state.Set)
            {
                if (activeTargetKeys is not null && !activeTargetKeys.Contains(targetKey))
                {
                    continue;
                }

                anyChecked = true;
                readings.TryGet(targetKey, out var current, out var present);
                if (!expected.Matches(current, present))
                {
                    allMatch = false;
                    break;
                }
            }

            if (!anyChecked)
            {
                continue;
            }

            if (allMatch)
            {
                return (state.Label, false);
            }
        }

        return fallback is not null ? (fallback.Label, true) : (null, false);
    }
}
