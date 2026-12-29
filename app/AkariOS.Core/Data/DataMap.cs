using System.Collections;

namespace AkariOS.Core.Data;

/// <summary>
/// A built-in data record: string keys (case-insensitive, as in the old PowerShell data files), in order.
/// Pure C# data built by CatalogData; never parsed at runtime.
/// </summary>
public sealed class DataMap : IReadOnlyDictionary<string, object?>
{
    private readonly List<KeyValuePair<string, object?>> _items = [];
    private readonly Dictionary<string, object?> _map = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A map built in code.</summary>
    public static DataMap Of(params (string Key, object? Value)[] items)
    {
        var h = new DataMap();
        foreach (var (k, v) in items) h.TryAdd(k, v);
        return h;
    }

    /// <summary>A copy with the key set (added, or replaced in place).</summary>
    public DataMap With(string key, object? value)
    {
        var h = new DataMap();
        foreach (var (k, v) in _items) h.TryAdd(k, string.Equals(k, key, StringComparison.OrdinalIgnoreCase) ? value : v);
        h.TryAdd(key, value);
        return h;
    }

    internal bool TryAdd(string key, object? value)
    {
        if (!_map.TryAdd(key, value)) return false;
        _items.Add(new(key, value));
        return true;
    }

    public object? this[string key] => _map[key];
    public IEnumerable<string> Keys => _items.Select(p => p.Key);
    public IEnumerable<object?> Values => _items.Select(p => p.Value);
    public int Count => _items.Count;
    public bool ContainsKey(string key) => _map.ContainsKey(key);
    public bool TryGetValue(string key, out object? value) => _map.TryGetValue(key, out value);
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The value under the key, or null when it is missing.</summary>
    public object? Get(string key) => _map.TryGetValue(key, out var v) ? v : null;
}

/// <summary>Shared data text that can't be read (RegReader), with its position (1-based).</summary>
public sealed class DataFormatException(string message, int line, int column) : Exception($"line {line}, column {column}: {message}")
{
    public int Line { get; } = line;
    public int Column { get; } = column;
}
