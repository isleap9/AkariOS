using AkariOS.Core.Machine;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Tests;

public sealed class PcFactsTests : IDisposable
{
    private readonly TestKey _key = new();

    public void Dispose() => _key.Dispose();

    private sealed class Pc : IHardware
    {
        public bool Broken { get; init; }
        private T Say<T>(T value) => Broken ? throw new System.Management.ManagementException("no WMI") : value;
        public IReadOnlyList<int> ChassisTypes() => [];
        public IReadOnlyList<string> DisplayDeviceIds() => [];
        public BoardInfo? Board() => Say(new BoardInfo("ASUSTeK  COMPUTER INC.", "Default string"));
        public IReadOnlyList<GraphicsInfo> Graphics() => Say<IReadOnlyList<GraphicsInfo>>([new("GeForce", 2560, 1440, 165), new("GeForce", 0, 0, 0)]);
        public long MemoryBytes() => Say(34359738368);
        public IReadOnlyList<DiskInfo> Disks() => Say<IReadOnlyList<DiskInfo>>([new("SSD", 1_000_204_886_016), new("SSD", 500_107_862_016)]);
    }

    private RegistryEngine Registry()
    {
        var reg = new RegistryEngine(_key.Paths);
        const string nt = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        reg.SetValue(nt, "ProductName", "Windows 10 Pro", "String");
        reg.SetValue(nt, "DisplayVersion", "24H2", "String");
        reg.SetValue(nt, "CurrentBuild", "26100", "String");
        reg.SetValue(nt, "UBR", 2033u, "DWord");
        reg.SetValue(@"HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "AMD Ryzen 7   ", "String");
        return reg;
    }

    [Fact]
    public void Says_what_the_pc_is()
    {
        Assert.Equal(
            ["Windows: Windows 11 Pro 24H2 (build 26100.2033)", "Processor: AMD Ryzen 7", "Graphics: GeForce", "Memory: 32 GB",
             "Motherboard: ASUSTeK COMPUTER INC.", "Storage: SSD (1 TB), SSD (500 GB)", "Display: 2560 × 1440 @ 165 Hz"],
            PcFacts.Read(Registry(), new Pc()).Select(f => $"{f.Label}: {f.Value}"));
    }

    [Fact]
    public void What_cannot_be_read_is_left_out()
    {
        Assert.Equal(["Windows", "Processor"], PcFacts.Read(Registry(), new Pc { Broken = true }).Select(f => f.Label));
        Assert.Equal(["Windows", "Processor"], PcFacts.Read(Registry(), null).Select(f => f.Label));
    }

    [Theory]
    [InlineData("Windows 10 Home", "22H2", "19045", "1", "Windows 10 Home 22H2 (build 19045.1)")]
    [InlineData("", "", "", "", "")]
    public void Windows_line(string product, string version, string build, string revision, string line) =>
        Assert.Equal(line, PcFacts.Windows(product, version, build, revision));
}
