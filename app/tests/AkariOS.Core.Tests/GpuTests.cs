using AkariOS.Core.Gpus;

namespace AkariOS.Core.Tests;

public sealed class GpuTests : IDisposable
{
    private sealed class Lines : IAkariLog
    {
        public List<string> All { get; } = [];
        public void Write(string message) => All.Add(message);
        public void WriteFile(string message) => All.Add(message);
    }

    private (GpuSignIn SignIn, GpuProfileStore Store, Lines Log, string Marker) SignIn()
    {
        var store = new GpuProfileStore(Path.Combine(_dir, "gpu-profiles.json"));
        var marker = Path.Combine(_dir, "gpu-sign-in.txt");
        var log = new Lines();
        return (new GpuSignIn(store, new GpuTryMarker(marker), log), store, log, marker);
    }

    private static GpuCard NvCard(uint bus = 7) => GpuCard.From(new(Nv, "GeForce", null, null, null, bus, null, null, null, null))!;

    [Fact]
    public void Sign_in_sets_each_cards_profile_and_the_marker_stays_until_it_settles()
    {
        var (signIn, store, log, marker) = SignIn();
        var card = new FakeNvmlCard();
        store.Load().Save(Nv, "Quiet", new GpuTuning(200, 2500, 0, 0));
        store.SetSignIn(Nv, "Quiet");
        Assert.Equal(["GeForce"], signIn.Apply(() => [NvCard()], () => [card]));
        Assert.Equal((200, (int?)2500), (card.Power, card.Max));
        Assert.True(File.Exists(marker));
        Assert.Contains(log.All, l => l.StartsWith("Applied: GeForce: Quiet at sign-in", StringComparison.Ordinal));
        signIn.Settled();
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public void A_marker_left_from_the_last_sign_in_sets_nothing_and_turns_sign_in_off()
    {
        var (_, store, log, marker) = SignIn();
        store.Load().Save(Nv, "Fast", new GpuTuning(250, null, 100, 0));
        store.SetSignIn(Nv, "Fast");
        File.WriteAllText(marker, "Fast");
        var card = new FakeNvmlCard();
        var signIn = new GpuSignIn(store, new GpuTryMarker(marker), log);   // the next sign-in finds it
        Assert.Empty(signIn.Apply(() => [NvCard()], () => [card]));
        Assert.Empty(card.Calls);
        Assert.False(File.Exists(marker));
        var after = new GpuProfileStore(store.Path).Load();
        Assert.Equal((0, GpuSignIn.StoppedText, 1), (after.SignIn.Count, after.TurnedOff, after.Profiles.Count));
    }

    [Fact]
    public void A_missing_card_or_a_refusal_is_logged_and_nothing_waits()
    {
        var (signIn, store, log, marker) = SignIn();
        store.Load().Save(Nv, "Quiet", new GpuTuning(200, null, 0, 0));
        store.SetSignIn(Nv, "Quiet");
        Assert.Empty(signIn.Apply(() => [NvCard(bus: 9)], () => [new FakeNvmlCard()]));
        Assert.Contains(log.All, l => l.StartsWith("Skipped: graphics card settings at sign-in: Quiet", StringComparison.Ordinal));
        var card = new FakeNvmlCard();
        card.Refuse.Add("power");
        Assert.Empty(signIn.Apply(() => [NvCard()], () => [card]));
        Assert.Contains(log.All, l => l.StartsWith("Failed: GeForce: Quiet at sign-in", StringComparison.Ordinal));
        Assert.False(File.Exists(marker));
        // nothing picked: nothing read
        store.SetSignIn(Nv, null);
        Assert.Empty(signIn.Apply(() => throw new InvalidOperationException("not read"), () => []));
    }

    [Fact]
    public void Fans_are_set_never_below_the_floor_and_go_back_to_the_driver()
    {
        var card = new FakeNvmlCard();
        var t = new GpuTuner(card);
        Assert.Equal(new GpuRange(GpuLimits.SafeFanMin, 100), t.Limits.Fan);
        Assert.Equal("Fan speed: 30 to 100 %", t.Check(t.Limits.Defaults with { Fan = 20 }));
        t.SetChecked(t.Limits.Defaults with { Fan = 70 });
        Assert.Equal(["fan 70", "power 250", "max 0", "core 0", "memory 0"], card.Calls);
        Assert.Equal("Fans at 70 %", t.Current().Text(t.Limits.Defaults));
        card.Calls.Clear();
        t.Reset();
        Assert.Equal((null, "fan 0"), (card.Fan, card.Calls[0]));
        card.Calls.Clear();
        t.Reset();   // the driver's fans already: not touched
        Assert.DoesNotContain(card.Calls, c => c.StartsWith("fan", StringComparison.Ordinal));
        // a refused fan puts the earlier settings back
        card.Once.Add("power");
        Assert.Throws<InvalidOperationException>(() => t.Set(t.Limits.Defaults with { Fan = 50, Power = 200 }));
        Assert.Equal((null, 250), (card.Fan, card.Power));
        Assert.Null(new GpuLimits(null, 0, null, null, null) { Fan = new(0, 20) }.Safe().Fan);
    }

    [Fact]
    public void The_profile_file_keeps_profiles_per_card_and_a_broken_one_is_empty()
    {
        var (_, store, _, _) = SignIn();
        store.Load().Save(Nv, "A", new GpuTuning(200, null, 0, 0));
        store.Save("other", "A", new GpuTuning(null, null, 10, null) { Fan = 55 });
        store.Save(Nv, "a", new GpuTuning(210, null, 0, 0));   // same name: replaced
        store.SetSignIn(Nv, "A");
        Assert.Throws<ArgumentException>(() => store.SetSignIn(Nv, "B"));
        var read = new GpuProfileStore(store.Path).Load();
        Assert.Equal([new GpuProfile("a", Nv, new(210, null, 0, 0))], read.Of(Nv));
        Assert.Equal([new GpuProfile("a", Nv, new(210, null, 0, 0))], read.AtSignIn());
        Assert.Equal(55, read.Find("other", "A")!.Settings.Fan);
        read.Delete(Nv, "A");
        Assert.Empty(new GpuProfileStore(store.Path).Load().SignIn);
        File.WriteAllText(store.Path, "{ not json");
        Assert.Empty(new GpuProfileStore(store.Path).Load().Profiles);
    }

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-gpu-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static GpuAdapter Adapter(string id, uint? speed = null, uint? width = null, uint? max = null, uint? maxWidth = null, object? memory = null, string? version = null) =>
        new(id, "Card", version, null, memory, 7, speed, width, max, maxWidth);

    private static string? Fact(GpuAdapter a, string label) => GpuCard.From(a)?.Facts.FirstOrDefault(f => f.Label == label)?.Value;

    private const string Nv = @"PCI\VEN_10DE&DEV_2F04&SUBSYS_0000\1";

    [Theory]
    [InlineData(Nv, GpuVendor.Nvidia)]
    [InlineData(@"PCI\VEN_1002&DEV_744C\1", GpuVendor.Amd)]
    [InlineData(@"pci\ven_8086&dev_56a0\1", GpuVendor.Intel)]
    [InlineData(@"PCI\VEN_1414&DEV_008E\1", null)]
    [InlineData(@"ROOT\BASICDISPLAY\0000", null)]
    public void Only_the_three_makers_cards_are_cards(string id, GpuVendor? vendor) => Assert.Equal(vendor, GpuCard.From(Adapter(id))?.Vendor);

    [Fact]
    public void Facts_say_the_driver_memory_and_link()
    {
        Assert.Equal("560.94 (32.0.15.6094)", Fact(Adapter(Nv, version: "32.0.15.6094"), "Driver"));
        Assert.Equal("31.0.24027.1012", Fact(Adapter(@"PCI\VEN_1002&DEV_744C\1", version: "31.0.24027.1012"), "Driver"));
        Assert.Equal("12 GB", Fact(Adapter(Nv, memory: 12884901888L), "Memory"));
        Assert.Equal("2 GB", Fact(Adapter(Nv, memory: BitConverter.GetBytes(2147483648u)), "Memory"));
        Assert.Null(Fact(Adapter(Nv), "Memory"));
        Assert.Equal("PCIe 4.0 x16", Fact(Adapter(Nv, 4, 16, 4, 16), "PCIe link"));
        Assert.Equal("PCIe 4.0 x8 now; the card supports PCIe 4.0 x16", Fact(Adapter(Nv, 4, 8, 4, 16), "PCIe link"));
        Assert.Equal("PCIe 1.0 x16 now; up to PCIe 5.0 x16 (the speed drops while idle)", Fact(Adapter(Nv, 1, 16, 5, 16), "PCIe link"));
        Assert.Null(Fact(Adapter(Nv, 0, 16), "PCIe link"));
        Assert.Equal("10DE:2F04", Fact(Adapter(Nv), "Hardware id"));
    }

    [Fact]
    public void Offsets_stay_below_what_the_driver_takes()
    {
        var l = new GpuTuner(new FakeNvmlCard()).Limits;
        Assert.Equal((GpuLimits.SafeCore, GpuLimits.SafeMemory, new GpuRange(175, 250)), (l.Core, l.Memory, l.Power));
        Assert.Equal(new GpuRange(-100, 50), new GpuLimits(null, 0, null, new(-100, 50), null).Safe().Core);
        Assert.Null(new GpuLimits(null, 0, null, new(400, 900), null).Safe().Core);
        Assert.False(new GpuLimits(null, 0, null, null, null).Any);
    }

    [Theory]
    [InlineData(260, null, 0, 0)]
    [InlineData(100, null, 0, 0)]
    [InlineData(250, 4000, 0, 0)]
    [InlineData(250, null, 301, 0)]
    [InlineData(250, null, 0, 1501)]
    public void Nothing_outside_the_limits_reaches_the_card(int power, int? max, int core, int memory)
    {
        var card = new FakeNvmlCard();
        Assert.Throws<ArgumentException>(() => new GpuTuner(card).Set(new(power, max, core, memory)));
        Assert.Empty(card.Calls);
    }

    [Fact]
    public void Settings_are_set_and_reset()
    {
        var card = new FakeNvmlCard();
        var t = new GpuTuner(card);
        t.SetChecked(new(200, 2500, 150, 500));
        Assert.Equal((200, 2500, 150, 500), (card.Power, card.Max, card.Core, card.Memory));
        Assert.Equal(new GpuTuning(200, 2500, 150, 500), t.Current());
        Assert.Equal("Power limit 200 W, Core clock at most 2500 MHz, Core +150 MHz, Memory +500 MHz", t.Current().Text(t.Limits.Defaults));
        t.Reset();
        Assert.Equal((250, null, 0, 0), (card.Power, card.Max, card.Core, card.Memory));
        Assert.Equal("The driver's own settings", t.Current().Text(t.Limits.Defaults));
    }

    [Theory]
    [InlineData("power")]
    [InlineData("max")]
    [InlineData("core")]
    [InlineData("memory")]
    public void A_refused_setting_puts_the_others_back(string refused)
    {
        var card = new FakeNvmlCard { Power = 240, Core = 10 };
        var t = new GpuTuner(card);
        card.Once.Add(refused);
        Assert.Contains("refused", Assert.Throws<InvalidOperationException>(() => t.Set(new(200, 2500, 150, 500))).Message);
        Assert.Equal((240, null, 10, 0), (card.Power, card.Max, card.Core, card.Memory));
        Assert.Equal(new GpuTuning(240, null, 10, 0), t.Current());
    }

    [Fact]
    public void Failing_to_put_them_back_says_so()
    {
        var card = new FakeNvmlCard();
        card.Refuse.Add("memory");
        Assert.Contains("restart the PC", Assert.Throws<InvalidOperationException>(() => new GpuTuner(card).Set(new(200, null, 0, 500))).Message);
    }

    [Fact]
    public void A_value_the_driver_changes_is_a_failure()
    {
        var card = new FakeNvmlCard();
        var t = new GpuTuner(card);
        card.Bend = true;
        Assert.Contains("something else", Assert.Throws<InvalidOperationException>(() => t.SetChecked(new(200, null, 0, 0))).Message);
    }

    [Fact]
    public void A_card_without_a_setting_is_never_asked_for_it()
    {
        var card = new FakeNvmlCard { Driver = new(new(100, 150), 150, null, null, null) };
        var t = new GpuTuner(card);
        Assert.Equal(new GpuTuning(150, null, null, null), t.Limits.Defaults);
        Assert.Equal("Core offset: not on this card", t.Check(new(120, null, 50, null)));
        t.SetChecked(new(120, null, null, null));
        Assert.Equal(["power 120"], card.Calls);
    }

    [Fact]
    public void Only_a_higher_clock_is_an_overclock()
    {
        Assert.False(new GpuTuning(200, 2500, -50, 0).Overclocks);
        Assert.True(new GpuTuning(250, null, 1, 0).Overclocks);
        Assert.True(new GpuTuning(250, null, null, 100).Overclocks);
    }

    [Fact]
    public void The_reading_names_what_holds_the_clocks_back()
    {
        var r = new GpuReading(1, 1, 1, 1, 1, 1, 1, 1, 0x4 | 0x40 | 0x400);
        Assert.Equal("power limit, temperature", r.Limit);
        Assert.Equal("", (r with { Reasons = 0x1 }).Limit);
    }

    [Fact]
    public void The_marker_is_left_only_by_a_try_that_did_not_end()
    {
        var path = Path.Combine(_dir, "x", "gpu-try.txt");
        var m = new GpuTryMarker(path);
        Assert.False(m.Left);
        m.Begin("200 W");
        Assert.True(new GpuTryMarker(path).Left);
        m.End();
        Assert.False(new GpuTryMarker(path).Left);
        m.End();
    }

    // rule 12: the real parts can't be made in a test
    [Fact]
    public void The_real_parts_are_guarded()
    {
        Assert.Throws<InvalidOperationException>(() => new NvmlDll());
        Assert.Throws<InvalidOperationException>(() => new CfgMgrGpuAdapters());
    }
}
