using System.Reflection;
using AkariOS.Core.Sources;

namespace AkariOS.Catalog;

/// <summary>The non-script data files embedded in this assembly (images, .reg, .txt, app configs, presets).</summary>
public sealed class CatalogFiles : ISourceFiles
{
    public static CatalogFiles Live { get; } = new();

    private readonly Assembly _assembly = typeof(CatalogFiles).Assembly;
    private readonly Dictionary<string, string> _names;

    public CatalogFiles()
    {
        _names = _assembly.GetManifestResourceNames().ToDictionary(n => n.Replace('\\', '/'), n => n, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<string> List(string prefix) =>
        _names.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();

    public bool Exists(string path) => _names.ContainsKey(path);

    public byte[] ReadBytes(string path)
    {
        if (!_names.TryGetValue(path, out var name)) throw new FileNotFoundException($"{path} is not embedded");
        using var s = _assembly.GetManifestResourceStream(name)!;
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }
}
