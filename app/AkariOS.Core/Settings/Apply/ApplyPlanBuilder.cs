using System.Globalization;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Settings;

/// <summary>Builds typed <see cref="ApplyOp"/>s from a setting, a state and the live build. Performs no OS access.</summary>
public static class ApplyPlanBuilder
{
    public static IReadOnlyList<ApplyOp> Build(Setting setting, string stateLabel, WinBuild? build = null, bool reset = false)
    {
        var state = setting.GetState(stateLabel)
            ?? throw new ArgumentException($"No state labelled '{stateLabel}' on setting '{setting.Id}'.", nameof(stateLabel));
        return Build(setting, state, build, reset);
    }

    public static IReadOnlyList<ApplyOp> Build(Setting setting, SettingState state, WinBuild? build = null, bool reset = false)
    {
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(state);

        var ops = new List<ApplyOp>();

        // A state that IS this build's Windows default writes its ResetSet on any apply, not only the reset button:
        // "put this how Windows has it" must not depend on which button asked.
        var resetWrites = reset || state.HasRole(RoleKind.WindowsDefault, build);

        // A setting applied through a .reg import does not write its registry targets; those are detect-only.
        var appliesViaRegContent = setting.States.Any(s => s.Effects.OfType<RegContentEffect>().Any());

        foreach (var target in setting.Targets)
        {
            if (build is { } activeBuild && !target.IsActiveOn(activeBuild))
            {
                continue;
            }

            switch (target)
            {
                case RegTarget reg:
                {
                    if (reg.ReadOnly || appliesViaRegContent)
                    {
                        break;
                    }

                    StateValue declared;
                    var resetNamed = false;
                    if (resetWrites && state.ResetSet is { } resetSet && resetSet.TryGetValue(reg.Key, out var resetValue))
                    {
                        declared = resetValue;
                        resetNamed = true;
                    }
                    else if (!state.Set.TryGetValue(reg.Key, out var setValue))
                    {
                        continue; // the state does not cover this target (a fallback's partial Set, for example)
                    }
                    else
                    {
                        declared = setValue;
                    }

                    foreach (var path in reg.Paths)
                    {
                        // Windows ships no Group Policy values, so a default apply deletes a policy path whatever
                        // value the state accepts; a mirror's non-policy paths still receive the declared write.
                        var value = resetWrites && !resetNamed && RegTarget.IsPolicyPath(path)
                            ? StateValue.Absent
                            : declared;

                        if (reg.PerNetworkInterface || reg.PerMonitor)
                        {
                            if (value.DeleteOnWrite)
                            {
                                ops.Add(new RegistryPerSubkeyDeleteOp(reg, path));
                            }
                            else if (value.WritePayload is { } subPayload)
                            {
                                ops.Add(new RegistryPerSubkeyWriteOp(reg, path, subPayload));
                            }
                        }
                        else if (reg.CompositeStringKey is { } compositeKey)
                        {
                            ops.Add(new RegistryCompositeSetOp(reg, path, compositeKey, value.WritePayload?.ToString()));
                        }
                        else if (reg.BitMask is { } bitMask && reg.ByteIndex is { } bitIndex)
                        {
                            ops.Add(new RegistryBitSetOp(reg, path, bitIndex, bitMask, BoolPayload(value)));
                        }
                        else if (reg.ByteOnly && reg.ByteIndex is { } byteIndex)
                        {
                            var byteValue = value.WritePayload is { } bytePayload ? Convert.ToByte(bytePayload, CultureInfo.InvariantCulture) : (byte)0;
                            ops.Add(new RegistryByteSetOp(reg, path, byteIndex, byteValue));
                        }
                        else if (reg.ListItem is { } listItem)
                        {
                            ops.Add(new RegistryListItemSetOp(reg, path, reg.ListPrefix, listItem, BoolPayload(value)));
                        }
                        else if (reg.StringFlagMask is { } flagMask)
                        {
                            ops.Add(new RegistryStringFlagSetOp(reg, path, flagMask, reg.StringFlagAbsentBase, BoolPayload(value)));
                        }
                        else
                        {
                            if (reg.LockWhenValue is not null)
                            {
                                ops.Add(new RegistryUnlockKeyOp(reg, path));
                            }

                            if (value.DeleteOnWrite)
                            {
                                ops.Add(new RegistryDeleteOp(reg, path));
                            }
                            else if (value.WritePayload is { } writePayload)
                            {
                                ops.Add(new RegistryWriteOp(reg, path, writePayload));
                                if (reg.LockWhenValue is { } lockValue
                                    && Convert.ToInt64(writePayload, CultureInfo.InvariantCulture) == lockValue)
                                {
                                    ops.Add(new RegistryLockKeyOp(reg, path));
                                }
                            }
                            else if (value.AcceptsAnyPresent)
                            {
                                ops.Add(new RegistryEnsureKeyOp(reg, path));
                            }
                        }
                    }

                    break;
                }

                case TaskTarget task:
                    if (state.Set.TryGetValue(task.Key, out var taskValue) && taskValue.WritePayload is { } taskPayload)
                    {
                        ops.Add(new TaskSetOp(task, Convert.ToBoolean(taskPayload, CultureInfo.InvariantCulture)));
                    }

                    break;

                case PowerCfgTarget power:
                    // A powercfg selection applies the chosen option's value to both AC and DC contexts.
                    if (state.Set.TryGetValue(power.Key, out var powerValue) && powerValue.WritePayload is { } powerPayload)
                    {
                        var value = Convert.ToInt32(powerPayload, CultureInfo.InvariantCulture);
                        ops.Add(new PowerCfgSetOp(power, PowerContext.AC, value));
                        ops.Add(new PowerCfgSetOp(power, PowerContext.DC, value));
                    }

                    break;
            }
        }

        // Windows keeps each address family's servers as one list, so all DNS targets become a single write.
        if (setting.Targets.OfType<DnsTarget>().Any(target => state.Set.ContainsKey(target.Key))
            && DnsServers(setting, key => state.Set.GetValueOrDefault(key)?.WritePayload) is { } servers)
        {
            ops.Add(new DnsSetOp(servers));
        }

        foreach (var effect in state.Effects)
        {
            ops.Add(new EffectOp(effect));
        }

        return ops;
    }

    /// <summary>Synthesizes a transient custom state from captured registry values (null deletes the value).</summary>
    public static IReadOnlyList<ApplyOp> BuildRegistryCustomState(
        Setting setting,
        IReadOnlyDictionary<string, object?> customValues,
        WinBuild? build = null)
    {
        var set = new Dictionary<string, StateValue>(StringComparer.Ordinal);
        foreach (var reg in setting.Targets.OfType<RegTarget>())
        {
            var valueName = reg.ValueName ?? "KeyExists";
            if (customValues.TryGetValue(valueName, out var value))
            {
                set[reg.Key] = value is null ? StateValue.Absent : StateValue.Of(value);
            }
        }

        return Build(setting, new SettingState { Label = Setting.CustomStateLabel, Set = set }, build);
    }

    /// <summary>Null when no server is filled in: an empty list means Automatic, and a bad entry must not silently reset DNS.</summary>
    public static IReadOnlyList<ApplyOp>? BuildDnsCustomState(Setting setting, IReadOnlyDictionary<string, object?> customValues)
        => DnsServers(setting, customValues.GetValueOrDefault) is { Count: > 0 } servers
            ? [new DnsSetOp(servers)]
            : null;

    /// <summary>
    /// Collects DNS server rows slot by slot. Null when a box holds something Windows would refuse: a wrong address
    /// family, an alternate without a preferred address, or a manual template that is not https.
    /// </summary>
    public static IReadOnlyList<DnsServer>? DnsServers(Setting setting, Func<string, object?> valueOf)
    {
        var targets = setting.Targets.OfType<DnsTarget>().ToList();

        string? Text(DnsSlot slot, DnsPart part)
            => targets.FirstOrDefault(target => target.Slot == slot && target.Part == part) is { } target
               && valueOf(target.Key)?.ToString()?.Trim() is { Length: > 0 } text
                ? text
                : null;

        var servers = new List<DnsServer>();
        foreach (var (preferred, alternate, ipv6) in new[]
                 {
                     (DnsSlot.Preferred, DnsSlot.Alternate, false),
                     (DnsSlot.Preferred6, DnsSlot.Alternate6, true),
                 })
        {
            if (Text(alternate, DnsPart.Address) is not null && Text(preferred, DnsPart.Address) is null)
            {
                return null;
            }

            foreach (var slot in new[] { preferred, alternate })
            {
                if (Text(slot, DnsPart.Address) is not { } address)
                {
                    continue;
                }

                if (!(ipv6 ? DnsAddress.IsIPv6(address) : DnsAddress.IsIPv4(address)))
                {
                    return null;
                }

                var doh = int.TryParse(Text(slot, DnsPart.Encryption), out var mode) && Enum.IsDefined((DohMode)mode)
                    ? (DohMode)mode
                    : DohMode.Off;
                var template = doh == DohMode.Manual ? Text(slot, DnsPart.Template) : null;
                if (doh == DohMode.Manual && (template is null || !DnsAddress.IsTemplate(template)))
                {
                    return null;
                }

                var fallback = doh != DohMode.Off && bool.TryParse(Text(slot, DnsPart.Fallback), out var fallbackValue) && fallbackValue;
                servers.Add(new DnsServer(address, doh, template, fallback));
            }
        }

        return servers;
    }

    /// <summary>A custom value on a setting with no registry target: its <see cref="Setting.CustomStateScripts"/> are the apply.</summary>
    public static IReadOnlyList<ApplyOp> BuildCustomStateScripts(Setting setting)
        => setting.CustomStateScripts.Select(effect => (ApplyOp)new EffectOp(effect)).ToList();

    /// <summary>Builds the ops for a one-shot Action; registry writes become ordinary write ops, in authored order.</summary>
    public static IReadOnlyList<ApplyOp> BuildAction(Setting setting)
    {
        var ops = new List<ApplyOp>();
        foreach (var effect in setting.Effects)
        {
            if (effect is RegistryWriteEffect write)
            {
                var target = new RegTarget(write.ValueName, [write.Path], write.ValueName, write.Kind)
                {
                    IsGroupPolicy = write.IsGroupPolicy || RegTarget.IsPolicyPath(write.Path),
                };
                ops.Add(new RegistryWriteOp(target, write.Path, write.Value));
            }
            else
            {
                ops.Add(new EffectOp(effect));
            }
        }

        return ops;
    }

    public static IReadOnlyList<ApplyOp> BuildRegistryNumeric(Setting setting, int value, WinBuild? build = null)
    {
        var ops = new List<ApplyOp>();
        foreach (var target in setting.Targets)
        {
            if (build is { } activeBuild && !target.IsActiveOn(activeBuild))
            {
                continue;
            }

            if (target is not RegTarget reg || reg.ReadOnly)
            {
                continue;
            }

            object payload = reg.Type is RegistryValueType.String or RegistryValueType.ExpandString
                ? value.ToString(CultureInfo.InvariantCulture)
                : value;

            foreach (var path in reg.Paths)
            {
                ops.Add(new RegistryWriteOp(reg, path, payload));
            }
        }

        return ops;
    }

    public static IReadOnlyList<ApplyOp> BuildPowerCfgNumeric(Setting setting, IReadOnlyList<ContextValue> values)
        => BuildPowerCfgSystemValues(setting, values
            .Select(value => new ContextValue(value.Context, PowerCfgValues.ToSystem(value.Value, setting.Numeric?.Units)))
            .ToList());

    public static IReadOnlyList<ApplyOp> BuildPowerCfgSystemValues(Setting setting, IReadOnlyList<ContextValue> values)
    {
        var ops = new List<ApplyOp>();
        if (setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault() is not { } power)
        {
            return ops;
        }

        foreach (var value in values)
        {
            ops.Add(new PowerCfgSetOp(power, value.Context, value.Value));
        }

        return ops;
    }

    public static IReadOnlyList<ApplyOp> BuildPowerCfgSelectionAcDc(Setting setting, int acIndex, int dcIndex)
    {
        var ops = new List<ApplyOp>();
        if (setting.Targets.OfType<PowerCfgTarget>().FirstOrDefault() is not { } power)
        {
            return ops;
        }

        int? OptionValue(int index)
            => index >= 0 && index < setting.States.Count
               && setting.States[index].Set.TryGetValue(power.Key, out var value)
               && value.WritePayload is { } payload
                ? Convert.ToInt32(payload, CultureInfo.InvariantCulture)
                : null;

        if (OptionValue(acIndex) is { } acValue)
        {
            ops.Add(new PowerCfgSetOp(power, PowerContext.AC, acValue));
        }

        if (OptionValue(dcIndex) is { } dcValue)
        {
            ops.Add(new PowerCfgSetOp(power, PowerContext.DC, dcValue));
        }

        return ops;
    }

    private static bool BoolPayload(StateValue value)
        => value.WritePayload is { } payload && Convert.ToBoolean(payload, CultureInfo.InvariantCulture);
}
