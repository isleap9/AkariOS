using System.Globalization;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Live detection context for one detection batch. Shared machine reads are cached per batch: build/UBR,
/// scheduled task states, powercfg AC/DC values, active/installed power plans, DNS servers of the active adapter.
/// Guarded against direct construction under test; tests drive detection through fakes instead.
/// </summary>
public sealed class WindowsDetectionContext : IPrefetchableDetectionContext
{
    private const string CurrentVersionKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private static readonly string[] CriticalDlls = ["WaaSMedicSvc.dll", "wuaueng.dll"];

    private readonly IRegistryAccess _registry;
    private readonly ISystemParametersControl _systemParameters;
    private readonly IScheduledTaskStateService _tasks;
    private readonly IPowerSettingsReader _powerReader;
    private readonly IDnsService _dns;
    private readonly INetworkAdapterProbe _adapters;
    private readonly ISystemRestoreEnvironment _restore;
    private readonly IAkariLogService _log;
    private readonly string _system32Directory;

    private WinBuild? _currentBuild;
    private Dictionary<string, bool?> _taskCache = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, (int? Ac, int? Dc)> _powerCache = new(StringComparer.OrdinalIgnoreCase);
    private bool _powerPrefetched;
    private bool _planPrefetched;
    private string? _activePlanGuid;
    private IReadOnlyList<DynamicOption> _installedPlans = [];
    private IReadOnlyList<DnsServer>? _dnsServers;

    public WindowsDetectionContext(
        IRegistryAccess registry,
        ISystemParametersControl systemParameters,
        IScheduledTaskStateService tasks,
        IPowerSettingsReader powerReader,
        IDnsService dns,
        INetworkAdapterProbe adapters,
        ISystemRestoreEnvironment restore,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _systemParameters = systemParameters ?? throw new ArgumentNullException(nameof(systemParameters));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _powerReader = powerReader ?? throw new ArgumentNullException(nameof(powerReader));
        _dns = dns ?? throw new ArgumentNullException(nameof(dns));
        _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
        _restore = restore ?? throw new ArgumentNullException(nameof(restore));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("read live system state for detection");
        _system32Directory = Environment.GetFolderPath(Environment.SpecialFolder.System);
    }

    public WinBuild CurrentBuild => _currentBuild ??= ReadCurrentBuild();

    public object? GetValue(string keyPath, string? valueName) => _registry.GetValue(keyPath, valueName ?? string.Empty);

    public RegistryValueType? GetValueType(string keyPath, string? valueName) => _registry.GetValueType(keyPath, valueName ?? string.Empty);

    public object? GetMessageDuration(MessageDurationTarget target)
        => _systemParameters.GetMessageDuration()
           ?? throw new InvalidOperationException("Cannot read the active user's notification duration.");

    public IReadOnlyList<string> GetSubKeyNames(string keyPath) => _registry.GetSubKeyNames(keyPath);

    public bool KeyExists(string keyPath) => _registry.KeyExists(keyPath);

    public IReadOnlyList<DnsServer> DnsServersOfActiveAdapter()
        => _dnsServers ??= ActiveAdapterId() is { Length: > 0 } adapter ? _dns.Read(adapter) : [];

    public bool ActiveAdapterHasManualIp()
        => ActiveAdapterId() is { Length: > 0 } adapter
           && _registry.GetValue($@"{DnsService.Interfaces}\{adapter}", "EnableDHCP") is 0;

    public bool IsSystemRestoreEnabled() => _restore.IsEnabledForC();

    public bool CriticalUpdateDllsRenamed()
    {
        foreach (var dll in CriticalDlls)
        {
            var live = Path.Combine(_system32Directory, dll);
            var backup = Path.Combine(_system32Directory, $"{Path.GetFileNameWithoutExtension(dll)}_BAK.dll");
            if (File.Exists(backup) && !File.Exists(live))
            {
                return true;
            }
        }

        return false;
    }

    public bool FileExists(string path) => File.Exists(path);

    public string? ShellFolderPath(byte[] itemList)
    {
        // Windows stores a USHORT byte count followed by the ITEMIDLIST; a mismatched count is rejected.
        const int idListOffset = 2;
        if (itemList.Length <= idListOffset || BitConverter.ToUInt16(itemList, 0) != itemList.Length - idListOffset)
        {
            return null;
        }

        var handle = GCHandle.Alloc(itemList, GCHandleType.Pinned);
        try
        {
            var path = new char[260];
            var pidl = IntPtr.Add(handle.AddrOfPinnedObject(), idListOffset);
            if (!SHGetPathFromIDListW(pidl, path))
            {
                return null;
            }

            var end = Array.IndexOf(path, '\0');
            return new string(path, 0, end < 0 ? path.Length : end);
        }
        finally
        {
            handle.Free();
        }
    }

    public bool? ScheduledTaskEnabled(string taskPath)
    {
        if (_taskCache.TryGetValue(taskPath, out var enabled))
        {
            return enabled;
        }

        _log.Warning($"Scheduled task '{taskPath}' was not prefetched; returning null.");
        return null;
    }

    public int? PowerCfgValue(string subgroupGuid, string settingGuid, PowerContext context)
    {
        if (!_powerPrefetched)
        {
            _log.Warning($"Power setting '{settingGuid}' was read before a powercfg prefetch; returning null.");
            return null;
        }

        if (!_powerCache.TryGetValue(settingGuid, out var values))
        {
            return null;
        }

        return context == PowerContext.DC ? values.Dc : values.Ac;
    }

    public string? ActivePowerPlanGuid()
    {
        if (!_planPrefetched)
        {
            _log.Warning("The active power plan was read before a prefetch; returning null.");
        }

        return _activePlanGuid;
    }

    public IReadOnlyList<DynamicOption> InstalledPowerPlans()
    {
        if (!_planPrefetched)
        {
            _log.Warning("Installed power plans were read before a prefetch; returning none.");
        }

        return _installedPlans;
    }

    public async Task PrefetchAsync(IReadOnlyCollection<Setting> settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var build = CurrentBuild;

        // One batch read for every task path: opening the Task Scheduler service is the expensive part.
        var taskPaths = settings
            .SelectMany(setting => LiveTargets(setting, build).OfType<TaskTarget>())
            .Select(target => target.TaskPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (taskPaths.Count > 0)
        {
            var read = await Task.Run(() => _tasks.GetTasksEnabled(taskPaths), cancellationToken).ConfigureAwait(false);
            _taskCache = new Dictionary<string, bool?>(read, StringComparer.OrdinalIgnoreCase);
        }

        var powerTargets = settings
            .SelectMany(setting => LiveTargets(setting, build).OfType<PowerCfgTarget>())
            .Select(target => (target.SubgroupGuid, target.SettingGuid))
            .Distinct()
            .ToList();
        if (powerTargets.Count > 0)
        {
            _powerCache = await Task.Run(() =>
            {
                var cache = new Dictionary<string, (int? Ac, int? Dc)>(StringComparer.OrdinalIgnoreCase);
                foreach (var (subgroup, setting) in powerTargets)
                {
                    var probe = new PowerCfgTarget("detect", subgroup, setting, PowerModeSupport.Both);
                    cache[setting] = (
                        _powerReader.ReadValueIndex(probe, PowerContext.AC),
                        _powerReader.ReadValueIndex(probe, PowerContext.DC));
                }

                return cache;
            }, cancellationToken).ConfigureAwait(false);
            _powerPrefetched = true;
        }

        var needsPlan = settings.Any(setting => setting.Detector is PowerPlanDetector
                                                || setting.Options?.Source == OptionSource.PowerPlans);
        if (needsPlan)
        {
            _activePlanGuid = _powerReader.ActivePlanGuid()?.ToLowerInvariant();
            _installedPlans = _powerReader.InstalledPlans();
            _planPrefetched = true;
        }
    }

    private string? ActiveAdapterId() => _adapters.ActiveAdapterId();

    private WinBuild ReadCurrentBuild()
    {
        int build = 0;
        int revision = 0;
        if (int.TryParse(_registry.GetValue(CurrentVersionKey, "CurrentBuildNumber")?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedBuild))
        {
            build = parsedBuild;
        }

        if (int.TryParse(_registry.GetValue(CurrentVersionKey, "UBR")?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRevision))
        {
            revision = parsedRevision;
        }

        return new WinBuild(build, revision);
    }

    private static IEnumerable<Target> LiveTargets(Setting setting, WinBuild build)
        => setting.Targets.Where(target => target.AppliesTo.Count == 0 || target.AppliesTo.Any(range => range.Contains(build)));

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SHGetPathFromIDListW(IntPtr pidl, [Out] char[] path);
}

/// <summary>Creates one live detection context per batch. Guarded against use under test.</summary>
public sealed class WindowsDetectionContextFactory : IDetectionContextFactory
{
    private readonly IRegistryAccess _registry;
    private readonly ISystemParametersControl _systemParameters;
    private readonly IScheduledTaskStateService _tasks;
    private readonly IPowerSettingsReader _powerReader;
    private readonly IDnsService _dns;
    private readonly INetworkAdapterProbe _adapters;
    private readonly ISystemRestoreEnvironment _restore;
    private readonly IAkariLogService _log;

    public WindowsDetectionContextFactory(
        IRegistryAccess registry,
        ISystemParametersControl systemParameters,
        IScheduledTaskStateService tasks,
        IPowerSettingsReader powerReader,
        IDnsService dns,
        INetworkAdapterProbe adapters,
        ISystemRestoreEnvironment restore,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _systemParameters = systemParameters ?? throw new ArgumentNullException(nameof(systemParameters));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _powerReader = powerReader ?? throw new ArgumentNullException(nameof(powerReader));
        _dns = dns ?? throw new ArgumentNullException(nameof(dns));
        _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
        _restore = restore ?? throw new ArgumentNullException(nameof(restore));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("create a live detection context");
    }

    public IPrefetchableDetectionContext Create()
        => new WindowsDetectionContext(_registry, _systemParameters, _tasks, _powerReader, _dns, _adapters, _restore, _log);
}
