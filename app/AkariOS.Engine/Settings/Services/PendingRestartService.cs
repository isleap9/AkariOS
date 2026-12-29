using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Mutable import flag shared by the import coordinator and restart/pending services.</summary>
public sealed class ConfigImportState : IConfigImportState
{
    private readonly List<string> _notApplied = [];
    private readonly object _gate = new();

    public bool IsActive { get; set; }

    public IReadOnlyList<string> NotApplied
    {
        get
        {
            lock (_gate)
            {
                return _notApplied.ToArray();
            }
        }
    }

    public void ReportNotApplied(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        lock (_gate)
        {
            _notApplied.Add(message);
        }
    }

    public void ClearNotApplied()
    {
        lock (_gate)
        {
            _notApplied.Clear();
        }
    }
}

/// <summary>
/// Thread-safe set of setting ids waiting for an Explorer restart. Stores ids only; the UI maps them to names.
/// Registrations are ignored while a configuration import is running, since the import restarts Explorer itself.
/// </summary>
public sealed class PendingRestartService : IPendingRestartService
{
    private readonly IConfigImportState _importState;
    private readonly IAkariLogService _log;
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public PendingRestartService(IConfigImportState importState, IAkariLogService log)
    {
        _importState = importState ?? throw new ArgumentNullException(nameof(importState));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public event Action<bool>? Changed;

    public bool IsPending
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count > 0;
            }
        }
    }

    public IReadOnlyCollection<string> PendingSettingIds
    {
        get
        {
            lock (_gate)
            {
                return _pending.ToArray();
            }
        }
    }

    public void Register(string settingId)
    {
        if (string.IsNullOrWhiteSpace(settingId))
        {
            return;
        }

        if (_importState.IsActive)
        {
            _log.Info($"'{settingId}' was applied during a configuration import, which restarts Explorer itself.");
            return;
        }

        lock (_gate)
        {
            if (!_pending.Add(settingId))
            {
                return;
            }
        }

        _log.Info($"'{settingId}' applied; an Explorer restart is pending.");
        Changed?.Invoke(true);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            _pending.Clear();
        }

        _log.Info("Pending Explorer restart cleared.");
        Changed?.Invoke(false);
    }
}
