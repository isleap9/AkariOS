using AkariOS.Core.Registry;

namespace AkariOS.Core.Settings;

public enum SettingDetectionOutcome
{
    /// <summary>A declared state matched.</summary>
    Resolved,

    /// <summary>Present values matched no state; choosing a state writes a known value.</summary>
    Custom,

    /// <summary>A value exists but its stored type cannot satisfy the target's shape.</summary>
    Malformed,

    /// <summary>Detection itself failed; not actionable because applying would write blind.</summary>
    Undetermined,
}

/// <summary>Outcome of detecting a setting: the matched state label (null for Custom), why, and any catch-all.</summary>
public readonly record struct SettingDetection(string? Label, SettingDetectionOutcome Outcome, string? Detail = null)
{
    /// <summary>The fallback state answered for readings it does not itself describe.</summary>
    public bool CatchAll { get; init; }

    public static SettingDetection Resolved(string label) => new(label, SettingDetectionOutcome.Resolved);

    public static SettingDetection Custom => new(null, SettingDetectionOutcome.Custom);

    public static SettingDetection Malformed(string detail) => new(null, SettingDetectionOutcome.Malformed, detail);

    public static SettingDetection Undetermined(string detail) => new(null, SettingDetectionOutcome.Undetermined, detail);

    public static SettingDetection FromLabel(string? label) => label is null ? Custom : Resolved(label);
}

/// <summary>Target readings keyed by target key, as consumed by the state matcher.</summary>
public interface IStateReadings
{
    bool TryGet(string targetKey, out object? value, out bool present);
}

/// <summary>Custom detector for a dynamic setting; returns a state label, or null for Custom.</summary>
public interface IStateDetector
{
    string? Detect(Setting setting, IDetectionContext context);
}

/// <summary>
/// Everything detection may read from the machine. Implemented live by the Engine and faked in tests; no
/// implementation touches the system unless explicitly constructed for live use.
/// </summary>
public interface IDetectionContext
{
    WinBuild CurrentBuild { get; }

    object? GetValue(string keyPath, string? valueName);

    /// <summary>Only used to describe a malformed value in the log; detection itself never branches on it.</summary>
    RegistryValueType? GetValueType(string keyPath, string? valueName) => null;

    object? GetMessageDuration(MessageDurationTarget target) => GetValue(target.Paths[0], target.ValueName);

    IReadOnlyList<string> GetSubKeyNames(string keyPath);

    bool KeyExists(string keyPath);

    /// <summary>Servers on the active adapter, IPv4 then IPv6, in order; DHCP-leased adapters report none.</summary>
    IReadOnlyList<DnsServer> DnsServersOfActiveAdapter();

    /// <summary>Automatic DNS leaves a manually addressed adapter its servers, so it never reads as automatic.</summary>
    bool ActiveAdapterHasManualIp() => false;

    bool IsSystemRestoreEnabled();

    /// <summary>Null when the scheduled task does not exist on this system.</summary>
    bool? ScheduledTaskEnabled(string taskPath);

    int? PowerCfgValue(string subgroupGuid, string settingGuid, PowerContext context);

    string? ActivePowerPlanGuid();

    IReadOnlyList<DynamicOption> InstalledPowerPlans() => [];

    /// <summary>The Disabled update-policy state renames Windows Update's critical DLLs; a filesystem check.</summary>
    bool CriticalUpdateDllsRenamed() => false;

    /// <summary>Resolves a shell item list back to a folder path.</summary>
    string? ShellFolderPath(byte[] itemList) => null;

    bool FileExists(string path) => true;
}

/// <summary>Dictionary-backed readings used by discovery and tests.</summary>
public sealed class DictReadings : IStateReadings
{
    private readonly Dictionary<string, (object? Value, bool Present)> _readings = new(StringComparer.Ordinal);

    public void Set(string targetKey, object? value, bool present) => _readings[targetKey] = (value, present);

    public bool TryGet(string targetKey, out object? value, out bool present)
    {
        if (_readings.TryGetValue(targetKey, out var entry))
        {
            value = entry.Value;
            present = entry.Present;
            return true;
        }

        value = null;
        present = false;
        return false;
    }
}
