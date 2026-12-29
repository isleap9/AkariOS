using Microsoft.Win32;

namespace AkariOS.Core.Registry;

/// <summary>
/// What registry rows held before they were written, so a Tweak whose rows fail halfway can be put back
/// (<see cref="RegistryEngine.InvokeWhole"/>). Values are kept as stored (unexpanded, with their kind), a key about to be
/// deleted with everything in it. Keys' permissions are not kept.
/// </summary>
internal sealed class RegistryRollback(IRegistryPaths paths)
{
    private sealed record Value(string Name, object Data, RegistryValueKind Kind);

    private sealed record Tree(string Name, IReadOnlyList<Value> Values, IReadOnlyList<Tree> Keys);

    private readonly List<(string What, Action Restore)> _steps = [];

    /// <summary>Remembers what a row is about to change. One that can't be read is named by <see cref="Restore"/> if it comes to that.</summary>
    public void Remember(string path, string? name, bool deletesKey)
    {
        var what = name is null ? path : $@"{path}\{name}";
        try
        {
            var p = paths.Resolve(path);
            using var b = Open(p.Hive);
            var missing = FirstMissing(b, p.Sub);
            if (name is null)
            {
                var tree = deletesKey && missing is null && p.Sub.Length > 0 ? Read(b, p.Sub) : null;
                _steps.Add((what, () =>
                {
                    using var hive = Open(p.Hive);
                    if (tree is not null) Write(hive, p.Sub, tree);
                    else if (!deletesKey) RemoveEmpty(hive, p.Sub, missing);
                }));
                return;
            }
            var n = name == "(default)" ? "" : name;
            Value? before;
            using (var k = p.Sub.Length == 0 ? null : b.OpenSubKey(p.Sub)) before = One(p.Sub.Length == 0 ? b : k, n);
            _steps.Add((what, () =>
            {
                using var hive = Open(p.Hive);
                using (var key = before is null ? hive.OpenSubKey(p.Sub, writable: true) : hive.CreateSubKey(p.Sub, writable: true))
                {
                    if (before is null) key?.DeleteValue(n, throwOnMissingValue: false);
                    else key!.SetValue(n, before.Data, before.Kind);
                }
                RemoveEmpty(hive, p.Sub, missing);
            }));
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _steps.Add((what, () => throw e));
        }
    }

    /// <summary>The rows remembered, the one that failed included.</summary>
    public int Count => _steps.Count;

    /// <summary>Puts everything back, the last row first; the rows that could not be. The failed row (the last) may never
    /// have been written, so its own failure isn't counted.</summary>
    public IReadOnlyList<string> Restore()
    {
        var left = new List<string>();
        for (var i = _steps.Count - 1; i >= 0; i--)
        {
            try { _steps[i].Restore(); }
            catch (Exception)
            {
                if (i < _steps.Count - 1) left.Add(_steps[i].What);
            }
        }
        return left;
    }

    private static RegistryKey Open(RegistryHive hive) => RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);

    private static Value? One(RegistryKey? k, string name)
    {
        if (k is null || !k.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        return k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is { } data ? new Value(name, data, k.GetValueKind(name)) : null;
    }

    private static Tree Read(RegistryKey parent, string sub)
    {
        using var k = parent.OpenSubKey(sub) ?? throw new IOException($"{sub} could not be read");
        return new Tree(sub, [.. k.GetValueNames().Select(n => One(k, n)).OfType<Value>()], [.. k.GetSubKeyNames().Select(n => Read(k, n))]);
    }

    private static void Write(RegistryKey parent, string sub, Tree tree)
    {
        using var k = parent.CreateSubKey(sub, writable: true);
        foreach (var v in tree.Values) k.SetValue(v.Name, v.Data, v.Kind);
        foreach (var t in tree.Keys) Write(k, t.Name, t);
    }

    // the topmost part of the path that isn't there (null: the whole path is)
    private static string? FirstMissing(RegistryKey hive, string sub)
    {
        if (sub.Length == 0) return null;
        for (var i = sub.IndexOf('\\'); ; i = sub.IndexOf('\\', i + 1))
        {
            var part = i < 0 ? sub : sub[..i];
            using (var k = hive.OpenSubKey(part))
                if (k is null) return part;
            if (i < 0) return null;
        }
    }

    // the keys the write made, deepest first, while they are empty
    private static void RemoveEmpty(RegistryKey hive, string sub, string? first)
    {
        if (first is null) return;
        for (var s = sub; s.Length >= first.Length;)
        {
            using (var k = hive.OpenSubKey(s))
                if (k is not null && (k.ValueCount > 0 || k.SubKeyCount > 0)) return;
            hive.DeleteSubKey(s, throwOnMissingSubKey: false);
            var i = s.LastIndexOf('\\');
            if (i < 0) return;
            s = s[..i];
        }
    }
}
