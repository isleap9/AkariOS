using System.Globalization;

namespace AkariOS.Core.Settings;

/// <summary>Turns a setting's live targets into a detection result. Only targets active on the current build are read.</summary>
public static class CatalogDiscovery
{
    public static SettingDetection Detect(Setting setting, IDetectionContext context, PowerContext powerContext = PowerContext.AC)
    {
        if (setting.Detector is { } detector)
        {
            foreach (var target in setting.Targets)
            {
                if (!target.IsActiveOn(context.CurrentBuild))
                {
                    continue;
                }

                if (target is RegTarget reg && !reg.ApplyOnly && RegTargetReader.Read(reg, context).KindMismatch)
                {
                    return SettingDetection.Malformed(DescribeKindMismatch(reg, context));
                }
            }

            return SettingDetection.FromLabel(detector.Detect(setting, context));
        }

        var readings = new DictReadings();
        var activeKeys = new HashSet<string>(StringComparer.Ordinal);
        var regReadTargets = new List<RegTarget>();
        var allRegistry = true;

        foreach (var target in setting.Targets)
        {
            if (!target.IsActiveOn(context.CurrentBuild))
            {
                continue;
            }

            activeKeys.Add(target.Key);

            switch (target)
            {
                case RegTarget reg:
                {
                    var reading = RegTargetReader.Read(reg, context);
                    if (reading.KindMismatch && !reg.ApplyOnly)
                    {
                        return SettingDetection.Malformed(DescribeKindMismatch(reg, context));
                    }

                    readings.Set(reg.Key, reading.Value, reading.Present);
                    if (!reg.ApplyOnly)
                    {
                        regReadTargets.Add(reg);
                    }

                    break;
                }

                case TaskTarget task:
                {
                    var enabled = context.ScheduledTaskEnabled(task.TaskPath);
                    readings.Set(task.Key, enabled, enabled.HasValue);
                    allRegistry = false;
                    break;
                }

                case PowerCfgTarget power:
                {
                    var value = context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, powerContext);
                    readings.Set(power.Key, value, value.HasValue);
                    allRegistry = false;
                    break;
                }

                case DnsTarget dns:
                {
                    var (value, present) = ReadDns(dns, context);
                    readings.Set(dns.Key, value, present);
                    allRegistry = false;
                    break;
                }
            }
        }

        // A single non-override registry read target decides by precedence; every other shape matches all targets.
        var precedenceShaped = regReadTargets.Count(target => !IsOverride(target)) == 1;
        if (allRegistry && regReadTargets.Count > 0 && precedenceShaped)
        {
            return SettingDetection.FromLabel(DetectByPrecedence(setting.States, readings, regReadTargets));
        }

        var (label, catchAll) = StateDetectionEngine.Match(setting.States, readings, activeKeys);
        return SettingDetection.FromLabel(label) with { CatchAll = catchAll };
    }

    /// <summary>Reads one DNS dialog box from the active adapter's server list.</summary>
    public static (object? Value, bool Present) ReadDns(DnsTarget target, IDetectionContext context)
    {
        var isIPv6 = target.Slot is DnsSlot.Preferred6 or DnsSlot.Alternate6;
        var index = target.Slot is DnsSlot.Preferred or DnsSlot.Preferred6 ? 0 : 1;
        var server = context.DnsServersOfActiveAdapter()
            .Where(s => s.IsIPv6 == isIPv6)
            .ElementAtOrDefault(index);

        if (server is null)
        {
            return (null, false);
        }

        return target.Part switch
        {
            DnsPart.Address => (server.Address, true),
            _ when server.Doh == DohMode.Off => (null, false),
            DnsPart.Encryption => ((int)server.Doh, true),
            DnsPart.Template => (server.Template, server.Template is not null),
            _ => (server.Fallback, true),
        };
    }

    /// <summary>Reads the current numeric (slider) value in system units, if the setting exposes one.</summary>
    public static int? DetectValue(Setting setting, IDetectionContext context, PowerContext powerContext = PowerContext.AC)
    {
        foreach (var target in setting.Targets)
        {
            if (!target.IsActiveOn(context.CurrentBuild))
            {
                continue;
            }

            if (target is PowerCfgTarget power)
            {
                return context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, powerContext);
            }

            if (target is RegTarget reg && !reg.ReadOnly)
            {
                var reading = RegTargetReader.Read(reg, context);
                if (reading.KindMismatch)
                {
                    return null;
                }

                if (reading.Present)
                {
                    return ParseNumericReading(reading.Value);
                }

                return setting.Numeric?.WindowsDefault
                    .FirstOrDefault(value => value.Context is PowerContext.Always or PowerContext.AC)?.Value;
            }
        }

        return null;
    }

    private static string DescribeKindMismatch(RegTarget reg, IDetectionContext context)
    {
        foreach (var path in RegTargetReader.OrderHklmFirst(reg.Paths))
        {
            var raw = context.GetValue(path, reg.ValueName);
            if (raw is null)
            {
                continue;
            }

            var actual = context.GetValueType(path, reg.ValueName)?.ToString() ?? raw.GetType().Name;
            return $"'{reg.ValueName}' under '{path}' is stored as {actual} but the catalog expects {reg.Type}";
        }

        return $"'{reg.ValueName}' is stored under a type the catalog ({reg.Type}) cannot read";
    }

    private static bool IsOverride(RegTarget target) => target.IsGroupPolicy || target.Overrides;

    /// <summary>
    /// Precedence matching: a present override target wins, then the first present target, then the first target.
    /// A present value no state recognizes is Custom; an absent deciding value falls to the fallback state.
    /// </summary>
    private static string? DetectByPrecedence(
        IReadOnlyList<SettingState> states,
        IStateReadings readings,
        IReadOnlyList<RegTarget> regTargets)
    {
        bool Present(string key)
        {
            readings.TryGet(key, out _, out var present);
            return present;
        }

        var deciding = regTargets.FirstOrDefault(target => IsOverride(target) && Present(target.Key))
            ?? regTargets.FirstOrDefault(target => Present(target.Key))
            ?? regTargets[0];

        SettingState? fallback = null;
        foreach (var state in states)
        {
            if (state.IsFallback)
            {
                fallback = state;
            }

            if (state.Set.TryGetValue(deciding.Key, out var expected))
            {
                readings.TryGet(deciding.Key, out var current, out var present);
                if (expected.Matches(current, present))
                {
                    return state.Label;
                }
            }
        }

        return Present(deciding.Key) ? null : fallback?.Label;
    }

    private static int? ParseNumericReading(object? value) => value switch
    {
        int i => i,
        long l => (int)l,
        short s => s,
        byte b => b,
        uint ui => (int)ui,
        string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };
}
