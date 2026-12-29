namespace AkariOS.Core.Settings;

/// <summary>Synchronous side of applying a plan. Implemented live in the Engine and faked in tests.</summary>
public interface IStateWriter
{
    bool WriteRegistry(RegTarget target, string path, object value);

    bool SetMessageDuration(MessageDurationTarget target, int seconds)
        => WriteRegistry(target, target.Paths[0], seconds);

    bool DeleteRegistry(RegTarget target, string path);

    bool EnsureRegistryKey(RegTarget target, string path);

    bool UnlockKey(RegTarget target, string path);

    bool LockKey(RegTarget target, string path);

    bool SetRegistryBit(RegTarget target, string path, int byteIndex, byte bitMask, bool set);

    bool SetRegistryByte(RegTarget target, string path, int byteIndex, byte value);

    bool SetRegistryStringFlag(RegTarget target, string path, int flagMask, int absentBase, bool set);

    bool SetRegistryListItem(RegTarget target, string path, string prefix, string item, bool present);

    bool SetRegistryComposite(RegTarget target, string path, string compositeKey, string? subValue);

    bool WriteRegistryPerSubkey(RegTarget target, string parentPath, object value);

    bool DeleteRegistryPerSubkey(RegTarget target, string parentPath);

    bool SetTask(TaskTarget target, bool enabled);

    bool WritePowerCfgValue(PowerCfgTarget target, PowerContext context, int value);

    bool ActivatePowerPlan(string guid);

    bool SetSlideshow(DesktopSlideshowTarget target, string folder);

    bool SetDns(IReadOnlyList<DnsServer> servers);

    bool RunEffect(Effect effect);
}

/// <summary>Runs process-launching effects off the synchronous writer.</summary>
public interface IAsyncEffectRunner
{
    /// <summary>False also for an effect kind the runner does not recognise, so a new kind cannot silently no-op.</summary>
    Task<bool> RunAsync(Effect effect);

    /// <summary>Sequential: effects can mutate machine state and a plan may order them meaningfully.</summary>
    Task<IReadOnlyList<string>> RunAllAsync(IReadOnlyList<Effect> effects);
}
