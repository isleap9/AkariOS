using System.Globalization;
using AkariOS.Core.Data;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Machine;

/// <summary>A graphics card and what it draws now (0 = nothing connected to it).</summary>
public sealed record GraphicsInfo(string Name, int Width, int Height, int Hz);

/// <summary>A physical disk: its model and size in bytes.</summary>
public sealed record DiskInfo(string Model, long Bytes);

/// <summary>A line of Home's "This PC".</summary>
public sealed record PcFact(string Label, string Value);

/// <summary>Home's "This PC" (native only, after Akari Dash): what Windows says about the PC, read once, never watched.
/// What can't be read is left out.</summary>
public static class PcFacts
{
    private const string Nt = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    // what board makers leave in the firmware instead of a name
    private static readonly string[] Placeholders = ["To be filled by O.E.M.", "Default string", "System manufacturer", "System Product Name", "Not Applicable"];

    public static IReadOnlyList<PcFact> Read(RegistryEngine registry, IHardware? hardware)
    {
        string Reg(string path, string name) => Try(() => DataValues.Text(registry.GetValue(path, name))) ?? "";
        var list = new List<PcFact>();
        void Add(string label, string? value)
        {
            if (value is { Length: > 0 }) list.Add(new PcFact(label, value));
        }
        Add("Windows", Windows(Reg(Nt, "ProductName"), Reg(Nt, "DisplayVersion"), Reg(Nt, "CurrentBuild"), Reg(Nt, "UBR")));
        Add("Processor", Tidy(Reg(@"HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")));
        if (hardware is null) return list;
        var cards = Try(hardware.Graphics) ?? [];
        Add("Graphics", Join(cards.Select(g => Tidy(g.Name))));
        Add("Memory", Try(() => (object)hardware.MemoryBytes()) is long m and > 0 ? $"{Math.Round(m / 1073741824.0, 1).ToString("0.#", CultureInfo.InvariantCulture)} GB" : null);
        Add("Motherboard", Try(hardware.Board) is { } b ? Board(b) : null);
        Add("Storage", Join((Try(hardware.Disks) ?? []).Select(d => Tidy(d.Model) is { Length: > 0 } model ? d.Bytes > 0 ? $"{model} ({Size(d.Bytes)})" : model : ""), distinct: false));
        Add("Display", Join(cards.Where(g => g is { Width: > 0, Height: > 0 }).Select(g => $"{g.Width} × {g.Height}{(g.Hz > 1 ? $" @ {g.Hz} Hz" : "")}")));
        return list;
    }

    /// <summary>"Windows 11 Pro 24H2 (build 26100.2033)": Windows 11 still calls itself Windows 10 in the registry.</summary>
    public static string Windows(string product, string version, string build, string revision)
    {
        var name = Tidy(product);
        if (int.TryParse(build, CultureInfo.InvariantCulture, out var n) && n >= 22000 && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase)) name = "Windows 11" + name[10..];
        var number = build.Length == 0 ? "" : $"(build {build}{(revision.Length > 0 ? $".{revision}" : "")})";
        return string.Join(" ", new[] { name, Tidy(version), number }.Where(t => t.Length > 0));
    }

    private static string Board(BoardInfo b) =>
        string.Join(" ", new[] { Tidy(b.Manufacturer), Tidy(b.Product) }.Where(t => t.Length > 0 && !Placeholders.Contains(t, StringComparer.OrdinalIgnoreCase)));

    /// <summary>As disk makers label them (a "1 TB" disk has 1,000,204,886,016 bytes).</summary>
    public static string Size(long bytes) => bytes >= 1_000_000_000_000
        ? $"{Math.Round(bytes / 1e12, 1).ToString("0.#", CultureInfo.InvariantCulture)} TB"
        : $"{Math.Round(bytes / 1e9).ToString("0", CultureInfo.InvariantCulture)} GB";

    private static string Join(IEnumerable<string> parts, bool distinct = true)
    {
        var list = parts.Where(p => p.Length > 0);
        return string.Join(", ", distinct ? list.Distinct(StringComparer.OrdinalIgnoreCase) : list);
    }

    private static string Tidy(string? text) => string.Join(" ", (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static T? Try<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception e) when (e is System.Management.ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException
            or System.Security.SecurityException or IOException or InvalidCastException) { return null; }
    }
}
