using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>
/// In-process notification bus for applied settings. Each listener is isolated so a faulty subscriber cannot
/// break an apply or stop other listeners from refreshing.
/// </summary>
public sealed class SettingEventBus : ISettingEventBus
{
    private readonly IAkariLogService? _log;
    private readonly object _gate = new();
    private Action<SettingAppliedEvent>? _handlers;

    public SettingEventBus(IAkariLogService? log = null) => _log = log;

    public event Action<SettingAppliedEvent>? SettingApplied
    {
        add
        {
            lock (_gate)
            {
                _handlers += value;
            }
        }
        remove
        {
            lock (_gate)
            {
                _handlers -= value;
            }
        }
    }

    public void Publish(SettingAppliedEvent settingApplied)
    {
        Action<SettingAppliedEvent>? handlers;
        lock (_gate)
        {
            handlers = _handlers;
        }

        if (handlers is null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList().Cast<Action<SettingAppliedEvent>>())
        {
            try
            {
                handler(settingApplied);
            }
            catch (Exception ex)
            {
                _log?.Warning($"A setting-applied listener failed: {ex.Message}");
            }
        }
    }
}
