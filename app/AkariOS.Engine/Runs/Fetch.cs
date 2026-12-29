using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;

namespace AkariOS.Core.Runs;

/// <summary>What the banner shows about this PC (Get-AkariFetchFacts); a null fact wasn't read and is left out.</summary>
public sealed record FetchFacts
{
    public string User { get; init; } = "";
    public string Computer { get; init; } = "";
    public bool Is64 { get; init; } = true;
    public int Threads { get; init; }
    public string? Product { get; init; }
    public string? Release { get; init; }
    public string? Build { get; init; }
    public long? Ubr { get; init; }
    public DateTime? Installed { get; init; }
    public string? Maker { get; init; }
    public string? Model { get; init; }
    public string? BoardMaker { get; init; }
    public string? Board { get; init; }
    public string? Cpu { get; init; }
    public long? CpuMHz { get; init; }
    public DateTime? Boot { get; init; }
    public double? MemTotal { get; init; }
    public double? MemFree { get; init; }
    public IReadOnlyList<string> Gpus { get; init; } = [];
    public string? Resolution { get; init; }
    public string? Drive { get; init; }
    public double? DiskTotal { get; init; }
    public double? DiskFree { get; init; }
}

/// <summary>
/// The launch banner's fetch (Console.ps1: Get-AkariFetchLines, ConvertTo-AkariBannerRows, after winfetch / fastfetch,
/// ideas only): this PC's facts beside the logo, the palette's colours by name (Palette). FetchTests compares it with
/// the PowerShell app through Oracle/Export-Fetch.ps1.
/// </summary>
public static partial class Fetch
{
    /// <summary>$AkariConsolePalette: WinUI's colours and the logo's red, by name.</summary>
    public static readonly IReadOnlyDictionary<string, (byte R, byte G, byte B)> Palette = new Dictionary<string, (byte, byte, byte)>
    {
        ["Logo"] = (255, 45, 58), ["LogoWhite"] = (243, 243, 243),
        ["White"] = (243, 243, 243), ["Gray"] = (197, 197, 197), ["DarkGray"] = (124, 124, 124), ["Black"] = (12, 12, 12),
        ["Red"] = (255, 95, 109), ["DarkRed"] = (200, 16, 46), ["Green"] = (108, 203, 95), ["DarkGreen"] = (16, 124, 16),
        ["Yellow"] = (252, 225, 0), ["DarkYellow"] = (157, 93, 0), ["Cyan"] = (96, 205, 255), ["DarkCyan"] = (58, 150, 221),
        ["Blue"] = (76, 194, 255), ["DarkBlue"] = (0, 95, 184), ["Magenta"] = (216, 59, 1), ["DarkMagenta"] = (136, 23, 152),
    };

    /// <summary>A palette name as a ConsoleColor, for a console without 24-bit colour ($AkariConsoleFallback).</summary>
    public static ConsoleColor Fallback(string name) => name switch
    {
        "Logo" => ConsoleColor.Red,
        "LogoWhite" => ConsoleColor.White,
        _ => Enum.TryParse<ConsoleColor>(name, out var c) ? c : ConsoleColor.Gray,
    };

    /// <summary>The 24-bit escape for a palette name, "" for an unknown one.</summary>
    public static string Escape(string name) => Palette.TryGetValue(name, out var c) ? $"\u001b[38;2;{c.R};{c.G};{c.B}m" : "";

    public const string FgReset = "\u001b[39m";
    private const char Block = '█';

    /// <summary>One printed piece: its text and its palette colour's name.</summary>
    public sealed record Segment(string Text, string Color);

    public sealed record Line(string Label, string Value);

    [GeneratedRegex(@"^(System Product Name|System manufacturer|To be filled by O\.E\.M\.|Default string|O\.E\.M\.|Not Applicable)$", RegexOptions.IgnoreCase)]
    private static partial Regex Junk();

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex("^Windows 10", RegexOptions.IgnoreCase)] private static partial Regex Win10();
    [GeneratedRegex("GHz", RegexOptions.IgnoreCase)] private static partial Regex Ghz();
    [GeneratedRegex(@"[+=]+|\.+| +")] private static partial Regex Runs();

    /// <summary>Format-AkariUsage: "3.42 GiB / 7.98 GiB (42%)".</summary>
    public static string Usage(double used, double total) =>
        string.Format(CultureInfo.InvariantCulture, "{0:0.00} GiB / {1:0.00} GiB ({2:0}%)", used / (1L << 30), total / (1L << 30), total != 0 ? 100 * used / total : 0);

    /// <summary>Format-AkariUptime: "2 days, 3 hours, 4 mins".</summary>
    public static string Uptime(TimeSpan span)
    {
        if (span.TotalMinutes < 1) return "less than a minute";
        var p = new List<string>();
        foreach (var (n, unit) in new[] { (span.Days, "day"), (span.Hours, "hour"), (span.Minutes, "min") })
            if (n != 0) p.Add($"{n} {unit}{(n != 1 ? "s" : "")}");
        return string.Join(", ", p);
    }

    private static string Clean(string? s)
    {
        var t = Spaces().Replace(s ?? "", " ").Trim();
        return Junk().IsMatch(t) ? "" : t;
    }

    /// <summary>Get-AkariFetchLines: the facts as the banner's lines in fastfetch's order.</summary>
    public static IReadOnlyList<Line> Lines(FetchFacts f, DateTime now)
    {
        var ci = CultureInfo.InvariantCulture;
        var output = new List<Line>();
        void Add(string label, string? value) { if (!string.IsNullOrWhiteSpace(value)) output.Add(new Line(label, value.Trim())); }
        if (!string.IsNullOrEmpty(f.Product))
        {
            var name = f.Product;
            // Windows 11 still calls itself Windows 10 in the registry
            if (int.TryParse(f.Build, out var b) && b >= 22000) name = Win10().Replace(name, "Windows 11");
            Add("OS", $"{name} {(string.IsNullOrEmpty(f.Release) ? "" : f.Release + " ")}[{(f.Is64 ? "64" : "32")}-bit]");
        }
        if (!string.IsNullOrEmpty(f.Build)) Add("Build", f.Build + (f.Ubr is { } u ? $".{u}" : ""));
        Add("Host", string.Join(" ", new[] { Clean(f.Maker), Clean(f.Model) }.Where(x => x.Length > 0)));
        Add("Board", string.Join(" ", new[] { Clean(f.BoardMaker), Clean(f.Board) }.Where(x => x.Length > 0)));
        if (!string.IsNullOrEmpty(f.Cpu))
        {
            var cpu = Clean(f.Cpu);
            if (f.CpuMHz is { } mhz && mhz != 0 && !Ghz().IsMatch(cpu)) cpu += string.Format(ci, " @ {0:0.0#} GHz", mhz / 1000.0);
            if (f.Threads != 0) cpu += $" ({f.Threads} threads)";
            Add("CPU", cpu);
        }
        var g = f.Gpus.Where(x => !string.IsNullOrEmpty(x)).ToList();
        for (var i = 0; i < g.Count; i++) Add(i > 0 ? $"GPU {i + 1}" : "GPU", Clean(g[i]));
        Add("Resolution", f.Resolution);
        if (f.MemTotal is { } mt && mt != 0) Add("Memory", Usage(mt - (f.MemFree ?? 0), mt));
        if (f.DiskTotal is { } dt && dt != 0) Add($"Disk ({f.Drive})", Usage(dt - (f.DiskFree ?? 0), dt));
        if (f.Boot is { } boot) Add("Uptime", Uptime(now - boot));
        if (f.Installed is { } inst) Add("Installed", inst.ToString("d MMM yyyy", ci));
        return output;
    }

    /// <summary>
    /// ConvertTo-AkariBannerRows: the logo (Banner.Art's rows: '.' = the white stroke, '+' / '=' = the red one, as
    /// solid blocks) and beside it user@pc, a rule, each line's label in the logo's red and its value, then a strip of
    /// the palette, centred on the logo's height; narrower than width = the facts under the logo.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Segment>> Rows(IReadOnlyList<string> art, IReadOnlyList<Line> lines, string user, string computer, int width)
    {
        var artW = art.Count > 0 ? art.Max(r => r.Length) : 0;
        var info = new List<List<Segment>>();
        if (user.Length > 0 || computer.Length > 0)
        {
            info.Add([new(user, "Logo"), new("@", "DarkGray"), new(computer, "Logo")]);
            info.Add([new(new string('─', user.Length + 1 + computer.Length), "DarkGray")]);
        }
        var labelW = lines.Count > 0 ? lines.Max(l => l.Label.Length) : 0;
        foreach (var l in lines) info.Add([new(l.Label.PadRight(labelW), "Logo"), new("  ", "DarkGray"), new(l.Value, "White")]);
        if (lines.Count > 0)
        {
            info.Add([]);
            info.Add([.. new[] { "DarkRed", "Logo", "Red", "Yellow", "Green", "Cyan", "Gray", "White" }.Select(c => new Segment(new string(Block, 3), c))]);
        }
        var infoW = info.Count > 0 ? info.Max(r => r.Sum(s => s.Text.Length)) : 0;
        var logo = art.Select(r => Runs().Matches(r.PadRight(artW)).Select(m =>
            m.Value[0] == ' ' ? new Segment(m.Value, "Gray")
            : new Segment(new string(Block, m.Value.Length), m.Value[0] == '.' ? "LogoWhite" : "Logo")).ToList()).ToList();
        var rows = new List<IReadOnlyList<Segment>>();
        var pad = new Segment("  ", "Gray");
        if (info.Count == 0 || 2 + artW + 4 + infoW > width)
        {
            foreach (var r in logo) rows.Add([pad, .. r]);
            if (info.Count > 0 && logo.Count > 0) rows.Add([]);
            foreach (var r in info) rows.Add([pad, .. r]);
            return rows;
        }
        var top = Math.Max(0, (int)Math.Floor((logo.Count - info.Count) / 2.0));
        var n = Math.Max(logo.Count, top + info.Count);
        for (var i = 0; i < n; i++)
        {
            var row = new List<Segment> { pad };
            if (i < logo.Count) row.AddRange(logo[i]); else row.Add(new Segment(new string(' ', artW), "Gray"));
            var k = i - top;
            if (k >= 0 && k < info.Count && info[k].Count > 0) { row.Add(new Segment("    ", "Gray")); row.AddRange(info[k]); }
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>Get-AkariFetchFacts: this PC's facts, each read on its own (a failed read is left out); the only reads.</summary>
    public static FetchFacts ReadFacts()
    {
        var f = new FetchFacts { User = Environment.UserName, Computer = Environment.MachineName, Is64 = Environment.Is64BitOperatingSystem, Threads = Environment.ProcessorCount };
        static object? Value(string key, string name) { try { return Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + key, name, null); } catch (Exception) { return null; } }
        static string? Text(string key, string name) => Value(key, name)?.ToString();
        static long? Number(string key, string name) => Value(key, name) is { } v ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : null;
        const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", bios = @"HARDWARE\DESCRIPTION\System\BIOS", cpu = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";
        var install = Number(cv, "InstallDate");
        f = f with
        {
            Product = Text(cv, "ProductName"), Release = Text(cv, "DisplayVersion"), Build = Text(cv, "CurrentBuild"), Ubr = Number(cv, "UBR"),
            Installed = install is { } s ? DateTimeOffset.FromUnixTimeSeconds(s).LocalDateTime : null,
            Maker = Text(bios, "SystemManufacturer"), Model = Text(bios, "SystemProductName"), BoardMaker = Text(bios, "BaseBoardManufacturer"), Board = Text(bios, "BaseBoardProduct"),
            Cpu = Text(cpu, "ProcessorNameString"), CpuMHz = Number(cpu, "~MHz"),
        };
        var options = new System.Management.EnumerationOptions { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            using var q = new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"), new ObjectQuery("SELECT LastBootUpTime, TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"), options);
            foreach (var o in q.Get())
                f = f with
                {
                    Boot = ManagementDateTimeConverter.ToDateTime(o["LastBootUpTime"].ToString()),
                    MemTotal = 1024 * Convert.ToDouble(o["TotalVisibleMemorySize"], CultureInfo.InvariantCulture),
                    MemFree = 1024 * Convert.ToDouble(o["FreePhysicalMemory"], CultureInfo.InvariantCulture),
                };
        }
        catch (Exception) { /* left out */ }
        try
        {
            using var q = new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"), new ObjectQuery("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController"), options);
            var gpus = new List<string>();
            string? res = null;
            foreach (var o in q.Get())
            {
                if (o["Name"]?.ToString() is { Length: > 0 } name) gpus.Add(name);
                if (res is null && o["CurrentHorizontalResolution"] is { } h && Convert.ToInt64(h, CultureInfo.InvariantCulture) != 0)
                    res = $"{h}x{o["CurrentVerticalResolution"]}";
            }
            f = f with { Gpus = gpus, Resolution = res };
        }
        catch (Exception) { /* left out */ }
        try
        {
            var drive = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
            var d = new DriveInfo(drive + "\\");
            f = f with { Drive = drive, DiskTotal = d.TotalSize, DiskFree = d.AvailableFreeSpace };
        }
        catch (Exception) { /* left out */ }
        return f;
    }
}
