namespace AkariOS.Core.Settings;

/// <summary>Result of reading one target. Malformed readings are never Present, so no matcher sees unusable data.</summary>
public readonly record struct TargetReading(object? Value, bool Present, bool KindMismatch)
{
    public static TargetReading Absent => new(null, false, false);

    public static TargetReading Of(object? value) => new(value, true, false);

    public static TargetReading Malformed => new(null, false, true);
}

/// <summary>Reads a <see cref="RegTarget"/> through a detection context, interpreting its surgical-edit shape.</summary>
public static class RegTargetReader
{
    public const string ShowOnlyPrefix = "showonly:";

    public static TargetReading Read(RegTarget target, IDetectionContext context)
    {
        if (target.ValueName is null)
        {
            return OrderHklmFirst(target.Paths).Any(context.KeyExists) ? TargetReading.Of(null) : TargetReading.Absent;
        }

        if (target.PerNetworkInterface || target.PerMonitor)
        {
            return ReadPerSubkey(target, context);
        }

        var raw = OrderHklmFirst(target.Paths)
            .Select(path => ReadValue(target, path, context))
            .FirstOrDefault(value => value is not null);

        if (raw is null)
        {
            return TargetReading.Absent;
        }

        if (target.CompositeStringKey is { } compositeKey)
        {
            if (raw is not string composite)
            {
                return TargetReading.Malformed;
            }

            return CompositeSubValue(composite, compositeKey) is { } found
                ? TargetReading.Of(found)
                : TargetReading.Absent;
        }

        if (target.ListItem is { } listItem)
        {
            if (raw is not string list)
            {
                return TargetReading.Malformed;
            }

            if (ListItems(list, target.ListPrefix) is { } items)
            {
                return TargetReading.Of(items.Contains(listItem, StringComparer.OrdinalIgnoreCase));
            }

            // A "showonly:" allow-list lists the pages that stay visible, so the item is hidden when it is absent.
            if (ShowOnlyItems(list) is { } allowed)
            {
                return TargetReading.Of(!allowed.Contains(listItem, StringComparer.OrdinalIgnoreCase));
            }

            return TargetReading.Of(false);
        }

        if (target.StringFlagMask is { } flagMask)
        {
            if (raw is not string flagText)
            {
                return TargetReading.Malformed;
            }

            return long.TryParse(flagText, out var flags)
                ? TargetReading.Of((flags & flagMask) == flagMask)
                : TargetReading.Absent;
        }

        if (target.BitMask is { } mask && target.ByteIndex is { } maskIndex)
        {
            if (raw is not byte[] maskBlob)
            {
                return TargetReading.Malformed;
            }

            return maskBlob.Length > maskIndex
                ? TargetReading.Of((maskBlob[maskIndex] & mask) == mask)
                : TargetReading.Absent;
        }

        if (target.ByteOnly && target.ByteIndex is { } byteIndex)
        {
            if (raw is not byte[] byteBlob)
            {
                return TargetReading.Malformed;
            }

            return byteBlob.Length > byteIndex
                ? TargetReading.Of((int)byteBlob[byteIndex])
                : TargetReading.Absent;
        }

        return TargetReading.Of(raw);
    }

    public static object? Read(Setting setting, string key, IDetectionContext context)
    {
        var target = setting.Targets.OfType<RegTarget>().First(t => t.Key == key);
        return Read(target, context).Value;
    }

    public static object? ReadValue(RegTarget target, string path, IDetectionContext context)
        => target is MessageDurationTarget duration
            ? context.GetMessageDuration(duration)
            : context.GetValue(path, target.ValueName);

    private static TargetReading ReadPerSubkey(RegTarget target, IDetectionContext context)
    {
        foreach (var path in OrderHklmFirst(target.Paths))
        {
            var values = context.GetSubKeyNames(path)
                .Select(subKey => context.GetValue($@"{path}\{subKey}", target.ValueName))
                .Where(value => value is not null)
                .ToList();

            if (values.Count == 0)
            {
                continue;
            }

            return values.All(value => SettingsValueComparer.AreEqual(value, values[0]))
                ? TargetReading.Of(values[0])
                : TargetReading.Absent;
        }

        return TargetReading.Absent;
    }

    private static string? CompositeSubValue(string composite, string key)
    {
        foreach (var entry in composite.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = entry.IndexOf('=');
            if (equals > 0 && string.Equals(entry[..equals], key, StringComparison.OrdinalIgnoreCase))
            {
                return entry[(equals + 1)..];
            }
        }

        return null;
    }

    /// <summary>
    /// Splits a prefixed semicolon list. Returns null when the value does not start with the prefix, so callers
    /// can leave lists they do not own alone.
    /// </summary>
    public static List<string>? ListItems(string value, string prefix)
        => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? value[prefix.Length..].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            : null;

    public static List<string>? ShowOnlyItems(string value) => ListItems(value, ShowOnlyPrefix);

    /// <summary>Machine hive first, so a machine value wins over a per-user mirror.</summary>
    public static IEnumerable<string> OrderHklmFirst(IReadOnlyList<string> paths)
        => paths.OrderByDescending(path => path.StartsWith(RegistryKeyPath.LocalMachine, StringComparison.OrdinalIgnoreCase));
}
