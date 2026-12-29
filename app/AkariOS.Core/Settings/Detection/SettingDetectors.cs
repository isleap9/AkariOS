namespace AkariOS.Core.Settings;

/// <summary>Detects a power-plan selection from the active scheme GUID.</summary>
public sealed class PowerPlanDetector : IStateDetector
{
    public static PowerPlanDetector Instance { get; } = new();

    public string? Detect(Setting setting, IDetectionContext context) => context.ActivePowerPlanGuid();
}

/// <summary>
/// Detects the shared folder view: the AllFolders preset decides when one is present. Without it, a machine
/// with no per-folder Bags or BagMRU entries reads as Automatic; one that has them reads as Custom so per-folder
/// views survive.
/// </summary>
public sealed class FolderViewDetector : IStateDetector
{
    private const string BagsPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags";
    private const string BagMruPath = @"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\BagMRU";

    private readonly string _automaticLabel;
    private readonly string _customLabel;

    public FolderViewDetector(string automaticLabel, string customLabel)
    {
        _automaticLabel = automaticLabel;
        _customLabel = customLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
    {
        var readings = new DictReadings();
        var anyPresent = false;
        foreach (var target in setting.Targets.OfType<RegTarget>())
        {
            var reading = RegTargetReader.Read(target, context);
            readings.Set(target.Key, reading.Value, reading.Present);
            anyPresent |= reading.Present;
        }

        if (!anyPresent)
        {
            var hasPerFolderEntries = context.GetSubKeyNames(BagsPath)
                .Any(name => !string.Equals(name, "AllFolders", StringComparison.OrdinalIgnoreCase));
            return hasPerFolderEntries || context.KeyExists(BagMruPath)
                ? _customLabel
                : _automaticLabel;
        }

        return StateDetectionEngine.Detect(setting.States, readings) ?? _customLabel;
    }
}

/// <summary>Detects a System Protection toggle from the real protection state of the system drive.</summary>
public sealed class SystemRestoreDetector : IStateDetector
{
    private readonly string _enabledLabel;
    private readonly string _disabledLabel;

    public SystemRestoreDetector(string enabledLabel, string disabledLabel)
    {
        _enabledLabel = enabledLabel;
        _disabledLabel = disabledLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
        => context.IsSystemRestoreEnabled() ? _enabledLabel : _disabledLabel;
}

/// <summary>
/// Detects a notification-area icon policy from the per-icon IsPromoted values: all promoted = show all, all
/// explicit zero = hide all, none/mixed = the custom state. A missing IsPromoted on one icon makes the machine
/// custom, so a single promoted default icon is never reported as "show all".
/// </summary>
public sealed class SystemTrayDetector : IStateDetector
{
    public const string KeyPath = @"HKEY_CURRENT_USER\Control Panel\NotifyIconSettings";

    private readonly string _showAllLabel;
    private readonly string _hideAllLabel;
    private readonly string _customLabel;

    public SystemTrayDetector(string showAllLabel, string hideAllLabel, string customLabel)
    {
        _showAllLabel = showAllLabel;
        _hideAllLabel = hideAllLabel;
        _customLabel = customLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
    {
        var subKeys = context.GetSubKeyNames(KeyPath);
        if (subKeys.Count == 0)
        {
            return _customLabel;
        }

        var explicitZero = 0;
        var promoted = 0;
        foreach (var subKey in subKeys)
        {
            var raw = context.GetValue($@"{KeyPath}\{subKey}", "IsPromoted");
            if (raw is null)
            {
                continue;
            }

            if (Convert.ToInt32(raw, System.Globalization.CultureInfo.InvariantCulture) == 1)
            {
                promoted++;
            }
            else
            {
                explicitZero++;
            }
        }

        if (promoted == subKeys.Count)
        {
            return _showAllLabel;
        }

        return explicitZero == subKeys.Count ? _hideAllLabel : _customLabel;
    }
}

/// <summary>
/// Detects the Windows Update policy mode. Registry matching cannot tell Disabled from Paused (both write the
/// same policy values), and the authoritative Disabled signal is the renamed update DLLs. Precedence: renamed
/// DLLs, live pause timestamps, DeferFeatureUpdates, notify-only AUOptions, then the default state.
/// </summary>
public sealed class UpdatePolicyDetector : IStateDetector
{
    public const string UxSettings = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
    public const string AuPolicyMachine = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
    public const string AuPolicyUser = @"HKEY_CURRENT_USER\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";

    private readonly string _defaultLabel;
    private readonly string _deferLabel;
    private readonly string _pausedLabel;
    private readonly string _disabledLabel;
    private readonly string _notifyLabel;

    public UpdatePolicyDetector(string defaultLabel, string deferLabel, string pausedLabel, string disabledLabel, string notifyLabel)
    {
        _defaultLabel = defaultLabel;
        _deferLabel = deferLabel;
        _pausedLabel = pausedLabel;
        _disabledLabel = disabledLabel;
        _notifyLabel = notifyLabel;
    }

    public string? Detect(Setting setting, IDetectionContext context)
    {
        if (context.CriticalUpdateDllsRenamed())
        {
            return _disabledLabel;
        }

        if (IsPaused(context))
        {
            return _pausedLabel;
        }

        if (context.GetValue(UxSettings, "DeferFeatureUpdates") is int defer && defer == 1)
        {
            return _deferLabel;
        }

        if (context.GetValue(AuPolicyMachine, "AUOptions") is 2 || context.GetValue(AuPolicyUser, "AUOptions") is 2)
        {
            return _notifyLabel;
        }

        return _defaultLabel;
    }

    private static bool IsPaused(IDetectionContext context)
        => context.GetValue(UxSettings, "PauseUpdatesStartTime") is not null
           || context.GetValue(UxSettings, "PauseUpdatesExpiryTime") is not null
           || context.GetValue(UxSettings, "PausedQualityDate") is not null
           || context.GetValue(UxSettings, "PausedFeatureDate") is not null;
}
