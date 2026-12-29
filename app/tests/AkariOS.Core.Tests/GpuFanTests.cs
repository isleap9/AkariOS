using AkariOS.Core.Gpus;

namespace AkariOS.Core.Tests;

public sealed class GpuFanTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-fans-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private sealed class Lines : IAkariLog
    {
        public List<string> All { get; } = [];
        public void Write(string message) => All.Add(message);
        public void WriteFile(string message) => All.Add(message);
    }

    private const string Nv = @"PCI\VEN_10DE&DEV_2F04&SUBSYS_0000\1";

    private static GpuCard Card() => GpuCard.From(new(Nv, "GeForce", null, null, null, 7, null, null, null, null))!;

    [Theory]
    [InlineData(20, 35)]
    [InlineData(40, 35)]
    [InlineData(47, 42)]
    [InlineData(70, 70)]
    [InlineData(80, 90)]
    [InlineData(95, 100)]
    public void A_curve_is_straight_lines_between_its_points(int temp, int speed) => Assert.Equal(speed, GpuFanCurve.Standard.Speed(temp));

    [Theory]
    [InlineData("40:30,85:100", true)]
    [InlineData("40:30", false)]
    [InlineData("40:20,85:100", false)]
    [InlineData("60:30,50:100", false)]
    [InlineData("40:80,85:60", false)]
    [InlineData("40:x,85:100", false)]
    public void Only_rising_curves_at_30_percent_or_more_are_curves(string points, bool valid) => Assert.Equal(valid, new GpuFanCurve(points).Valid);

    [Fact]
    public void The_page_points_are_kept_at_30_percent_or_more() =>
        Assert.Equal("40:30,55:45,70:70,85:100", GpuFanCurve.Of([10, 45, 70, 120]).Points);

    [Fact]
    public void Faster_at_once_slower_only_after_the_card_cooled_by_the_hysteresis()
    {
        var card = new FakeNvmlCard();
        var loop = new GpuFanLoop(new Lines());
        loop.Use([(card, GpuFanCurve.Standard)]);
        void At(int t)
        {
            card.Reading = card.Reading with { Temperature = t };
            loop.Step();
        }
        At(70);
        Assert.Equal(70, card.Fan);
        At(75);
        Assert.Equal(80, card.Fan);
        At(73);   // 76 % wanted, 2 °C cooler: kept
        Assert.Equal(80, card.Fan);
        At(71);   // 4 °C cooler: slower
        Assert.Equal(72, card.Fan);
        loop.Stop();
        Assert.Null(card.Fan);
    }

    [Fact]
    public void A_temperature_that_cannot_be_read_hands_the_fans_back()
    {
        var card = new FakeNvmlCard();
        var log = new Lines();
        var loop = new GpuFanLoop(log);
        loop.Use([(card, GpuFanCurve.Standard)]);
        loop.Step();
        Assert.NotNull(card.Fan);
        card.Dead = true;
        loop.Step();
        loop.Step();
        Assert.NotNull(card.Fan);
        loop.Step();
        Assert.Null(card.Fan);
        Assert.Empty(loop.Buses);
        Assert.Contains(log.All, l => l.StartsWith("Warning: fan curve", StringComparison.Ordinal));
    }

    [Fact]
    public void The_host_runs_the_files_curves_and_ends_when_none_is_left()
    {
        var store = new GpuProfileStore(Path.Combine(_dir, "gpu-profiles.json"));
        var card = new FakeNvmlCard();
        var host = new GpuFanHost(store, () => [(Card(), card)], new Lines());
        Assert.False(host.Refresh());   // no file: nothing to run

        store.Load().SetCurve(Nv, GpuFanCurve.Standard);
        var steps = 0;
        using var stop = new CancellationTokenSource();
        host.Run(stop.Token, _ =>
        {
            Assert.Equal(GpuFanCurve.Standard.Speed(39), card.Fan);
            if (++steps == 2)
            {
                // the page turns it off: the file changes
                new GpuProfileStore(store.Path).Load().SetCurve(Nv, null);
                File.SetLastWriteTimeUtc(store.Path, DateTime.UtcNow.AddSeconds(5));
            }
        });
        Assert.Equal((2, (int?)null), (steps, card.Fan));
        Assert.Throws<ArgumentException>(() => store.SetCurve(Nv, new GpuFanCurve("40:10,50:20")));
    }

    [Fact]
    public void A_sign_in_that_found_the_pc_stopped_also_turns_the_curves_off()
    {
        var store = new GpuProfileStore(Path.Combine(_dir, "gpu-profiles.json"));
        store.Load().SetCurve(Nv, GpuFanCurve.Standard);
        Assert.True(store.NeedsSignIn);
        store.TurnOff("why");
        Assert.Empty(new GpuProfileStore(store.Path).Load().Curves);
    }
}
