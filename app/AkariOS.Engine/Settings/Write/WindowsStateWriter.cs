using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Synchronous side of a plan: routes each operation to the service that owns it. Process-launching effects
/// arriving here are a routing bug and fail loudly; they belong to <see cref="IAsyncEffectRunner"/>.
/// </summary>
public sealed class WindowsStateWriter : IStateWriter
{
    private readonly RegistryStateService _registry;
    private readonly ISystemParametersControl _systemParameters;
    private readonly IScheduledTaskStateService _tasks;
    private readonly IPowerCfgApplier _powerCfg;
    private readonly IPowerPlanActivator _powerPlans;
    private readonly ISlideshowSetter _slideshow;
    private readonly IDnsService _dns;
    private readonly IAkariLogService _log;

    public WindowsStateWriter(
        RegistryStateService registry,
        ISystemParametersControl systemParameters,
        IScheduledTaskStateService tasks,
        IPowerCfgApplier powerCfg,
        IPowerPlanActivator powerPlans,
        ISlideshowSetter slideshow,
        IDnsService dns,
        IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _systemParameters = systemParameters ?? throw new ArgumentNullException(nameof(systemParameters));
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
        _powerCfg = powerCfg ?? throw new ArgumentNullException(nameof(powerCfg));
        _powerPlans = powerPlans ?? throw new ArgumentNullException(nameof(powerPlans));
        _slideshow = slideshow ?? throw new ArgumentNullException(nameof(slideshow));
        _dns = dns ?? throw new ArgumentNullException(nameof(dns));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public bool WriteRegistry(RegTarget target, string path, object value)
        => _registry.WriteRegistry(target, path, value);

    public bool SetMessageDuration(MessageDurationTarget target, int seconds)
    {
        // SystemParametersInfo with SPIF_UPDATEINIFILE applies and persists the value; the registry read and the
        // live read both have to agree before the write counts as applied.
        return _systemParameters.SetMessageDuration(seconds)
               && _systemParameters.GetMessageDuration() == seconds
               && Equals(_registry.ReadValue(target.Paths[0], target.ValueName), seconds);
    }

    public bool DeleteRegistry(RegTarget target, string path) => _registry.DeleteRegistry(target, path);

    public bool EnsureRegistryKey(RegTarget target, string path) => _registry.EnsureRegistryKey(target, path);

    public bool UnlockKey(RegTarget target, string path) => _registry.UnlockKey(target, path);

    public bool LockKey(RegTarget target, string path) => _registry.LockKey(target, path);

    public bool SetRegistryBit(RegTarget target, string path, int byteIndex, byte bitMask, bool set)
        => _registry.SetRegistryBit(target, path, byteIndex, bitMask, set);

    public bool SetRegistryByte(RegTarget target, string path, int byteIndex, byte value)
        => _registry.SetRegistryByte(target, path, byteIndex, value);

    public bool SetRegistryStringFlag(RegTarget target, string path, int flagMask, int absentBase, bool set)
        => _registry.SetRegistryStringFlag(target, path, flagMask, absentBase, set);

    public bool SetRegistryListItem(RegTarget target, string path, string prefix, string item, bool present)
        => _registry.SetRegistryListItem(target, path, prefix, item, present);

    public bool SetRegistryComposite(RegTarget target, string path, string compositeKey, string? subValue)
        => _registry.SetRegistryComposite(target, path, compositeKey, subValue);

    public bool WriteRegistryPerSubkey(RegTarget target, string parentPath, object value)
        => _registry.WriteRegistryPerSubkey(target, parentPath, value);

    public bool DeleteRegistryPerSubkey(RegTarget target, string parentPath)
        => _registry.DeleteRegistryPerSubkey(target, parentPath);

    public bool SetTask(TaskTarget target, bool enabled)
        => _tasks.SetTaskEnabled(target.TaskPath, enabled);

    public bool WritePowerCfgValue(PowerCfgTarget target, PowerContext context, int value)
        => _powerCfg.WriteValueIndex(target, context, value);

    public bool ActivatePowerPlan(string guid)
    {
        if (string.IsNullOrWhiteSpace(guid) || !Guid.TryParse(guid, out _))
        {
            _log.Error($"ActivatePowerPlan: invalid GUID '{guid}'.");
            return false;
        }

        return _powerPlans.EnsureActivatedAsync(guid).GetAwaiter().GetResult().Success;
    }

    public bool SetSlideshow(DesktopSlideshowTarget target, string folder) => _slideshow.Set(folder);

    public bool SetDns(IReadOnlyList<DnsServer> servers) => _dns.SetDns(servers);

    public bool RunEffect(Effect effect)
    {
        if (effect.IsAsyncIo)
        {
            _log.Error($"{effect.GetType().Name} must be deferred to the async effect runner, not run synchronously.");
            return false;
        }

        switch (effect)
        {
            case RegistryWriteEffect write:
            {
                var target = new RegTarget(write.ValueName, [write.Path], write.ValueName, write.Kind)
                {
                    IsGroupPolicy = write.IsGroupPolicy || RegTarget.IsPolicyPath(write.Path),
                };
                return _registry.WriteRegistry(target, write.Path, write.Value);
            }

            case PowerPlanEffect plan:
                return ActivatePowerPlan(plan.Guid);

            case SystemParameterEffect parameter:
                // The registry write already persists the value, so a refusal only delays it to the next sign-in.
                if (!_systemParameters.ApplyLive(parameter.Parameter, parameter.On))
                {
                    _log.Warning($"Windows did not take {parameter.Parameter} live; it applies at the next sign-in.");
                }

                return true;

            default:
                // Unknown effect kinds are not silently dropped by the caller; log and keep the apply result.
                _log.Warning($"No synchronous handler for effect kind {effect.GetType().Name}; treated as a no-op.");
                return true;
        }
    }
}
