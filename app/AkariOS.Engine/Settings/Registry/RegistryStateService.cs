using AkariOS.Core.Abstractions;
using System.Globalization;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Registry-side logic for <see cref="IStateWriter"/>: surgical edits, composite strings, list items with
/// allow-list inversion, per-subkey writes, ACL lock/unlock and protected-key deletion guards. Pure logic over
/// <see cref="IRegistryAccess"/> so every path is unit-testable without touching the registry.
/// </summary>
public sealed class RegistryStateService
{
    private const int MinimumDeleteDepth = 2;
    private const string Wow64Software = @"SOFTWARE\WOW6432Node\";
    private const string NumberedControlSet = @"SYSTEM\ControlSet";

    private readonly IRegistryAccess _registry;
    private readonly IAkariLogService _log;
    private readonly IServiceStartControl? _serviceStart;

    public RegistryStateService(IRegistryAccess registry, IAkariLogService log, IServiceStartControl? serviceStart = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _serviceStart = serviceStart;
    }

    // Keys directly under one of these are as critical as the branch itself (for example CurrentVersion).
    // The Policies branch is deliberately absent: vendor policy keys live there and policy cleanup deletes them.
    public static IReadOnlySet<string> ProtectedBranches { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        @"SOFTWARE\Classes",
        @"SOFTWARE\Microsoft",
        @"SOFTWARE\Microsoft\Windows",
        @"SOFTWARE\Microsoft\Windows\CurrentVersion",
        @"SOFTWARE\Microsoft\Windows NT",
        @"SOFTWARE\Microsoft\Windows NT\CurrentVersion",
        @"SYSTEM\CurrentControlSet",
        @"SYSTEM\CurrentControlSet\Control",
        @"SYSTEM\CurrentControlSet\Services",
    };

    public static IReadOnlySet<string> ProtectedSubKeyRoots { get; } = new HashSet<string>(
        ProtectedBranches.Concat(
        [
            @"SOFTWARE\Policies",
            @"SOFTWARE\Policies\Microsoft",
            @"SOFTWARE\Policies\Microsoft\Windows",
        ]),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True when deleting <paramref name="subKeyPath"/> would remove a critical Windows branch. WOW6432Node
    /// mirrors and numbered control sets are normalized first so neither spelling bypasses the guard.
    /// </summary>
    public static bool IsProtectedSubKeyPath(string subKeyPath)
    {
        var path = subKeyPath.Trim('\\');
        if (path.StartsWith(Wow64Software, StringComparison.OrdinalIgnoreCase))
        {
            path = @"SOFTWARE\" + path[Wow64Software.Length..];
        }

        if (path.StartsWith(NumberedControlSet, StringComparison.OrdinalIgnoreCase)
            && path.Length >= NumberedControlSet.Length + 3
            && IsThreeDigits(path.AsSpan(NumberedControlSet.Length, 3)))
        {
            path = @"SYSTEM\CurrentControlSet" + path[(NumberedControlSet.Length + 3)..];
        }

        var lastSeparator = path.LastIndexOf('\\');
        var parent = lastSeparator > 0 ? path[..lastSeparator] : path;
        return ProtectedSubKeyRoots.Contains(path) || ProtectedBranches.Contains(parent);
    }

    /// <summary>Reads a raw registry value (native CLR type) for writers that verify their own writes.</summary>
    public object? ReadValue(string keyPath, string? valueName) => _registry.GetValue(keyPath, valueName);

    public bool WriteRegistry(RegTarget target, string path, object value)
    {
        if (!_registry.EnsureKey(path) || !_registry.SetValue(path, target.ValueName ?? string.Empty, value, target.Type))
        {
            return false;
        }

        // The Service Control Manager keeps a service's Start type in memory; mirroring the write keeps it live.
        if (target.ValueName == "Start"
            && value is int start and >= 2 and <= 4
            && ServiceStartControl.ServiceNameOf(path) is { } service)
        {
            _serviceStart?.Apply(service, start);
        }

        return true;
    }

    public bool DeleteRegistry(RegTarget target, string path)
        => target.ValueName is null
            ? DeleteKey(path)
            : _registry.DeleteValue(path, target.ValueName);

    public bool EnsureRegistryKey(RegTarget target, string path) => _registry.EnsureKey(path);

    public bool UnlockKey(RegTarget target, string path) => _registry.SetKeyLock(path, locked: false);

    public bool LockKey(RegTarget target, string path) => _registry.SetKeyLock(path, locked: true);

    public bool SetRegistryBit(RegTarget target, string path, int byteIndex, byte bitMask, bool set)
        => ModifyBinary(path, target.ValueName ?? string.Empty, byteIndex,
            current => set ? (byte)(current | bitMask) : (byte)(current & ~bitMask));

    public bool SetRegistryByte(RegTarget target, string path, int byteIndex, byte value)
        => ModifyBinary(path, target.ValueName ?? string.Empty, byteIndex, _ => value);

    public bool SetRegistryStringFlag(RegTarget target, string path, int flagMask, int absentBase, bool set)
    {
        var name = target.ValueName ?? string.Empty;
        if (!_registry.EnsureKey(path))
        {
            return false;
        }

        // An absent or unparseable value starts from the OS-default base rather than zero.
        var flags = _registry.GetValue(path, name) is string raw && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : absentBase;
        flags = set ? flags | (uint)flagMask : flags & ~(long)flagMask;
        return _registry.SetValue(path, name, flags.ToString(CultureInfo.InvariantCulture), target.Type);
    }

    public bool SetRegistryListItem(RegTarget target, string path, string prefix, string item, bool present)
    {
        var name = target.ValueName ?? string.Empty;
        var current = _registry.GetValue(path, name) as string;

        // A "showonly:" allow-list carries the same fact inverted; never append a "hide:" list to it.
        if (current is not null
            && !current.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && RegTargetReader.ShowOnlyItems(current) is { } allowed)
        {
            return SetShowOnlyListItem(path, name, target.Type, allowed, item, hidden: present);
        }

        var items = current is null ? new List<string>() : RegTargetReader.ListItems(current, prefix);
        if (items is null)
        {
            if (!present)
            {
                return true;
            }

            items = [];
        }

        items.RemoveAll(existing => string.Equals(existing, item, StringComparison.OrdinalIgnoreCase));
        if (present)
        {
            items.Add(item);
        }

        if (items.Count == 0)
        {
            return current is null || _registry.DeleteValue(path, name);
        }

        return _registry.EnsureKey(path)
               && _registry.SetValue(path, name, prefix + string.Join(';', items), target.Type);
    }

    public bool SetRegistryComposite(RegTarget target, string path, string compositeKey, string? subValue)
    {
        var name = target.ValueName ?? string.Empty;
        if (!_registry.EnsureKey(path))
        {
            return false;
        }

        var pairs = ParseCompositePairs(_registry.GetValue(path, name)?.ToString() ?? string.Empty);
        if (subValue is not null)
        {
            pairs[compositeKey] = subValue;
        }
        else
        {
            pairs.Remove(compositeKey);
        }

        var merged = BuildCompositeString(pairs);
        var ok = _registry.SetValue(path, name, merged, RegistryValueType.String);
        _log.Info($"Updated composite key '{compositeKey}' in '{path}\\{name}' (success: {ok}).");
        return ok;
    }

    public bool WriteRegistryPerSubkey(RegTarget target, string parentPath, object value)
    {
        var subKeys = _registry.GetSubKeyNames(parentPath);
        if (subKeys.Count == 0)
        {
            // No monitors/adapters are registered under this root, so there is nothing to configure.
            _log.Info($"No subkeys under '{parentPath}' for a per-subkey write; nothing to apply.");
            return true;
        }

        var allSucceeded = true;
        foreach (var subKey in subKeys)
        {
            var subPath = $@"{parentPath}\{subKey}";
            if (!_registry.EnsureKey(subPath)
                || !_registry.SetValue(subPath, target.ValueName ?? string.Empty, value, target.Type))
            {
                allSucceeded = false;
            }
        }

        return allSucceeded;
    }

    public bool DeleteRegistryPerSubkey(RegTarget target, string parentPath)
    {
        var subKeys = _registry.GetSubKeyNames(parentPath);
        if (subKeys.Count == 0)
        {
            _log.Info($"No subkeys under '{parentPath}' for a per-subkey delete; nothing to remove.");
            return true;
        }

        var allSucceeded = true;
        foreach (var subKey in subKeys)
        {
            if (!_registry.DeleteValue($@"{parentPath}\{subKey}", target.ValueName ?? string.Empty))
            {
                allSucceeded = false;
            }
        }

        return allSucceeded;
    }

    public bool DeleteKey(string keyPath)
    {
        try
        {
            if (!RegistryKeyPath.TryParse(keyPath, out _, out var subKeyPath))
            {
                _log.Warning($"Cannot delete registry key '{keyPath}': invalid path.");
                return false;
            }

            // An absent key is already the state a delete asks for.
            if (!_registry.KeyExists(keyPath))
            {
                return true;
            }

            var segments = subKeyPath.Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < MinimumDeleteDepth)
            {
                _log.Warning($"Refusing to delete shallow registry key '{keyPath}' (depth {segments.Length} < {MinimumDeleteDepth}).");
                return false;
            }

            if (IsProtectedSubKeyPath(subKeyPath))
            {
                _log.Warning($"Refusing to delete protected registry key '{keyPath}'.");
                return false;
            }

            return _registry.DeleteKey(keyPath);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to delete registry key '{keyPath}'.", ex);
            return false;
        }
    }

    private bool SetShowOnlyListItem(
        string path,
        string name,
        RegistryValueType type,
        List<string> allowed,
        string item,
        bool hidden)
    {
        var removed = allowed.RemoveAll(existing => string.Equals(existing, item, StringComparison.OrdinalIgnoreCase));
        if (!hidden)
        {
            allowed.Add(item);
        }

        // An empty allow-list already hides every page, ours included.
        if (allowed.Count == 0 && removed == 0)
        {
            return true;
        }

        if (allowed.Count == 0)
        {
            _log.Warning($"'{item}' is the only entry in the showonly list at '{path}', so it was left as it is.");
            return false;
        }

        return _registry.SetValue(path, name, RegTargetReader.ShowOnlyPrefix + string.Join(';', allowed), type);
    }

    private bool ModifyBinary(string path, string valueName, int byteIndex, Func<byte, byte> transform)
    {
        try
        {
            var current = _registry.GetValue(path, valueName);
            var buffer = BinaryValueRecovery.Resolve(current, byteIndex);
            if (buffer is null)
            {
                _log.Error(
                    $"Refusing to edit '{path}\\{valueName}': expected REG_BINARY but found {current?.GetType().Name ?? "null"}, "
                    + "which has no safe byte representation. The value was left untouched.");
                return false;
            }

            if (BinaryValueRecovery.IsRecoveredFromString(current))
            {
                _log.Warning(
                    $"'{path}\\{valueName}' is stored as a string but the catalog expects REG_BINARY. "
                    + "Recovered its bytes from the UTF-16 content and rewriting the value as REG_BINARY.");
            }

            byte[] modified;
            if (buffer.Length <= byteIndex)
            {
                modified = new byte[byteIndex + 1];
                Array.Copy(buffer, modified, buffer.Length);
                modified[byteIndex] = transform(0);
            }
            else
            {
                modified = (byte[])buffer.Clone();
                modified[byteIndex] = transform(modified[byteIndex]);
            }

            return _registry.SetValue(path, valueName, modified, RegistryValueType.Binary);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to edit binary value at byte index {byteIndex} in '{path}\\{valueName}'.", ex);
            return false;
        }
    }

    private static Dictionary<string, string> ParseCompositePairs(string value)
    {
        var pairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(value))
        {
            return pairs;
        }

        foreach (var entry in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = entry.IndexOf('=');
            if (equals > 0)
            {
                pairs[entry[..equals]] = entry[(equals + 1)..];
            }
        }

        return pairs;
    }

    private static string BuildCompositeString(Dictionary<string, string> pairs)
        => pairs.Count == 0 ? string.Empty : string.Join(';', pairs.Select(pair => $"{pair.Key}={pair.Value}")) + ";";

    private static bool IsThreeDigits(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
