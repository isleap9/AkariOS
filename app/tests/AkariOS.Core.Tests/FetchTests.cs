using AkariOS.Core.Runs;
using AkariOS.Core.Sources;

namespace AkariOS.Core.Tests;

/// <summary>The console banner's fetch (Get-AkariFetchLines, ConvertTo-AkariBannerRows): the same lines and rows as the PowerShell app.</summary>
public sealed class FetchTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0);

    // Oracle/Export-Fetch.ps1's facts
    private static readonly FetchFacts Facts = new()
    {
        User = "akari", Computer = "GAMING-PC", Is64 = true, Threads = 16,
        Product = "Windows 10 Pro", Release = "24H2", Build = "26100", Ubr = 2605, Installed = new DateTime(2026, 3, 1),
        Maker = "Micro-Star International Co., Ltd.", Model = "System Product Name", BoardMaker = "ASUSTeK", Board = "  ROG   STRIX B650E-F ",
        Cpu = "AMD Ryzen 7 7800X3D 8-Core Processor           ", CpuMHz = 4200,
        Boot = Now.AddDays(-1).AddHours(-2).AddMinutes(-5), MemTotal = 32.0 * (1L << 30), MemFree = 20.5 * (1L << 30),
        Gpus = ["NVIDIA GeForce RTX 4080", "Intel(R) UHD Graphics"], Resolution = "2560x1440",
        Drive = "C:", DiskTotal = 1L << 40, DiskFree = 600.0 * (1L << 30),
    };

    private static IEnumerable<string> Strings(System.Text.Json.JsonElement e) => e.EnumerateArray().Select(x => x.GetString()!);

    private static List<string> Flat(IReadOnlyList<IReadOnlyList<Fetch.Segment>> rows) =>
        rows.Select(r => string.Join("|", r.Select(s => $"{s.Color}:{s.Text}"))).ToList();

    [Fact]
    public void Facts_that_were_not_read_are_left_out()
    {
        Assert.Empty(Fetch.Lines(new FetchFacts(), Now));
        Assert.Equal("Windows 11 Pro [64-bit]", Fetch.Lines(new FetchFacts { Product = "Windows 10 Pro", Build = "22631" }, Now)[0].Value);
    }
}
