using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Raw scheduled-task access by full task path. Implemented live via the Task Scheduler COM API.</summary>
public interface IScheduledTaskBackend
{
    /// <summary>Null when the task does not exist on this machine.</summary>
    bool? IsEnabled(string taskPath);

    bool SetEnabled(string taskPath, bool enabled);
}

/// <summary>Wraps the backend so missing tasks read as null and failures are logged, never thrown.</summary>
public sealed class ScheduledTaskStateService : IScheduledTaskStateService
{
    private readonly IScheduledTaskBackend _backend;
    private readonly IAkariLogService _log;

    public ScheduledTaskStateService(IScheduledTaskBackend backend, IAkariLogService log)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public bool? TaskEnabled(string taskPath)
    {
        try
        {
            return _backend.IsEnabled(taskPath);
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to query scheduled task state for '{taskPath}': {ex.Message}");
            return null;
        }
    }

    public IReadOnlyDictionary<string, bool?> GetTasksEnabled(IReadOnlyCollection<string> taskPaths)
    {
        ArgumentNullException.ThrowIfNull(taskPaths);
        var results = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        foreach (var taskPath in taskPaths)
        {
            results[taskPath] = TaskEnabled(taskPath);
        }

        return results;
    }

    public bool SetTaskEnabled(string taskPath, bool enabled)
    {
        try
        {
            // A task that is not on this PC is already in the disabled state. Treating "disable" as a no-op keeps
            // build-specific entries (Recall, Office, compatibility appraiser) from reporting a failure when the
            // task simply does not exist on this Windows release. There is nothing to enable, so that still fails.
            if (_backend.IsEnabled(taskPath) is null)
            {
                if (!enabled)
                {
                    _log.Info($"Scheduled task '{taskPath}' is not present on this PC; already disabled.");
                    return true;
                }

                _log.Warning($"Cannot enable scheduled task '{taskPath}': it is not present on this PC.");
                return false;
            }

            var ok = _backend.SetEnabled(taskPath, enabled);
            if (ok)
            {
                _log.Info($"{(enabled ? "Enabled" : "Disabled")} scheduled task '{taskPath}'.");
            }
            else
            {
                _log.Warning($"Could not {(enabled ? "enable" : "disable")} scheduled task '{taskPath}'.");
            }

            return ok;
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to {(enabled ? "enable" : "disable")} scheduled task '{taskPath}': {ex.Message}");
            return false;
        }
    }
}

/// <summary>Live Task Scheduler COM backend. Guarded against use under test.</summary>
public sealed class ComScheduledTaskBackend : IScheduledTaskBackend
{
    // ERROR_FILE_NOT_FOUND as an HRESULT: the Task Scheduler reports both "no such folder" and "no such task" this way.
    private const int TaskNotFoundHResult = unchecked((int)0x80070002);
    private const int TaskStateDisabled = 1;

    public ComScheduledTaskBackend()
    {
        LiveSystemGuard.ThrowIfUnderTest("query scheduled tasks");
    }

    public bool? IsEnabled(string taskPath)
    {
        using var scope = new ComScope();
        try
        {
            var service = Connect(scope);
            dynamic task = OpenTask(scope, service, taskPath);
            // State: 1 = Disabled, 3 = Ready, 4 = Running.
            return (int)task.State != TaskStateDisabled;
        }
        catch (Exception ex) when (IsTaskNotFound(ex))
        {
            return null;
        }
    }

    public bool SetEnabled(string taskPath, bool enabled)
    {
        using var scope = new ComScope();
        var service = Connect(scope);
        dynamic task = OpenTask(scope, service, taskPath);
        task.Enabled = enabled;
        return true;
    }

    private static dynamic Connect(ComScope scope)
    {
        var type = Type.GetTypeFromProgID("Schedule.Service")
            ?? throw new InvalidOperationException("The Task Scheduler COM class is not registered.");
        dynamic service = scope.Keep(Activator.CreateInstance(type)!);
        service.Connect();
        return service;
    }

    private static dynamic OpenTask(ComScope scope, dynamic service, string taskPath)
    {
        var lastSeparator = taskPath.LastIndexOf('\\');
        var folderPath = lastSeparator <= 0 ? "\\" : taskPath[..lastSeparator];
        var taskName = lastSeparator < 0 ? taskPath.TrimStart('\\') : taskPath[(lastSeparator + 1)..];
        dynamic folder = scope.Keep((object)service.GetFolder(folderPath));
        return scope.Keep((object)folder.GetTask(taskName));
    }

    // Dynamic dispatch can wrap the COMException carrying the HRESULT, so the chain is walked.
    private static bool IsTaskNotFound(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is FileNotFoundException || exception.HResult == TaskNotFoundHResult)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class ComScope : IDisposable
    {
        private readonly List<object> _objects = [];

        public dynamic Keep(object comObject)
        {
            _objects.Add(comObject);
            return comObject;
        }

        public void Dispose()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (Marshal.IsComObject(_objects[i]))
                    {
                        Marshal.ReleaseComObject(_objects[i]);
                    }
                }
                catch (Exception)
                {
                    // COM release during teardown is best effort.
                }
            }
        }
    }
}
