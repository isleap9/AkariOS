using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core;
using AkariOS.Core.Gpus;
using AkariOS.Core.Machine;
using AkariOS.Core.Tests;

namespace AkariOS.App.Tests;

/// <summary>The Graphics page on fake cards and a fake NVIDIA driver.</summary>
public sealed class GraphicsTests : IDisposable
{
    private readonly AppHarness _h = new();
    private readonly FakeNvmlCard _card = new();

    public void Dispose() => _h.Dispose();

    private string MarkerPath => Path.Combine(_h.Dir, "gpu-try.txt");

    private sealed class Adapters(params GpuAdapter[] all) : IGpuAdapters
    {
        public IReadOnlyList<GpuAdapter> All() => all;
    }

    private static GpuAdapter Nv(uint? bus = 7) => new(@"PCI\VEN_10DE&DEV_2F04\1", "GeForce RTX 5070", "32.0.16.1742", null, 12884901888L, bus, 4, 16, 4, 16);

    private (AppTest T, GraphicsViewModel Vm, FakeNvml Nvml) Make(params GpuAdapter[] adapters)
    {
        var nvml = new FakeNvml(_card);
        var t = _h.Make(AppHarness.Fixtures());
        t.Graphics(new Adapters(adapters.Length > 0 ? adapters : [Nv()]), nvml);
        var vm = t.GraphicsPage(new GpuTryMarker(MarkerPath));
        vm.OnNavigatedTo(null);
        return (t, vm, nvml);
    }

    private static Task Try(GpuPanel p) => p.TryCommand.ExecuteAsync(null);

    [Fact]
    public void A_card_shows_its_facts_numbers_and_settings()
    {
        var (t, vm, _) = Make();
        var p = Assert.Single(vm.Cards);
        Assert.Equal(("GeForce RTX 5070", true, true), (p.Name, p.HasNumbers, p.CanTune));
        Assert.Equal(["2670 MHz", "14001 MHz", "39 °C", "36 W", "0 %", "8 %", "2347 of 12227 MB", "nothing"], p.Numbers.Select(n => n.Value));
        Assert.Equal((250d, false, 0d, 0d), (p.Power, p.LimitClock, p.Core, p.Memory));
        Assert.Equal("Now: The driver's own settings", p.NowText);
        Assert.False(vm.IsEmpty);
        Assert.Empty(_card.Calls);

        _card.Reading = _card.Reading with { Temperature = 71, Reasons = 0x4 };
        t.Timers.Tick();
        Assert.Equal(("71 °C", "power limit"), (p.Numbers[2].Value, p.Numbers[7].Value));
        _card.Dead = true;
        t.Timers.Tick();
        Assert.All(p.Numbers, n => Assert.Equal("–", n.Value));
        vm.OnNavigatedFrom();
        Assert.True(t.Timers.All[0].Stopped);
    }

    [Fact]
    public void Other_makers_cards_and_a_card_the_driver_does_not_know_have_no_settings()
    {
        var (_, vm, _) = Make(new GpuAdapter(@"PCI\VEN_1002&DEV_744C\1", "Radeon", null, null, null, 7, null, null, null, null), Nv(bus: 9), Nv(bus: null));
        Assert.All(vm.Cards, p => Assert.False(p.CanTune || p.HasNumbers));
        Assert.Equal(3, vm.Cards.Count);
    }

    [Fact]
    public void Without_a_card_the_page_says_so()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var vm = t.GraphicsPage(new GpuTryMarker(MarkerPath));
        vm.OnNavigatedTo(null);
        Assert.True(vm.IsEmpty);
    }

    [Fact]
    public async Task Kept_settings_stay()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        (p.Power, p.LimitClock, p.Clock) = (200, true, 2500);
        await Try(p);
        Assert.Equal((200, 2500, true, GraphicsViewModel.TrySeconds, true), (_card.Power, _card.Max, p.Trying, p.Seconds, vm.IsBusy));
        Assert.Empty(t.Dialogs.Asked);   // nothing runs higher: not asked
        Assert.True(File.Exists(MarkerPath));
        Assert.Contains("Trying new graphics card settings", t.Closing.Running());
        p.KeepCommand.Execute(null);
        for (var i = 0; i < 30; i++) t.Timers.Tick();
        Assert.Equal((200, 2500, false, false), (_card.Power, _card.Max, p.Trying, vm.IsBusy));
        Assert.False(File.Exists(MarkerPath));
        Assert.Empty(t.Closing.Running());
        Assert.Contains(t.Toasts, x => x.StartsWith("Settings kept: Power limit 200 W, Core clock at most 2500 MHz", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Profiles_save_what_is_in_force_and_one_is_set_at_sign_in()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        Assert.Null(p.Profile);
        Assert.Equal([GpuPanel.Nothing], p.SignInChoices);
        p.Power = 200;
        await Try(p);
        p.KeepCommand.Execute(null);
        p.Power = 220;   // moved, not tried: the profile saves what is in force
        p.NewName = " Quiet ";
        p.SaveProfileCommand.Execute(null);
        Assert.Equal(("Quiet", ""), (p.Profile, p.NewName));
        Assert.Equal(new GpuTuning(200, null, 0, 0), vm.Store.Find(p.Card.InstanceId, "Quiet")!.Settings);
        p.SaveProfileCommand.Execute(null);
        Assert.Equal("Give the profile a name.", p.Error);

        p.SignIn = "Quiet";
        await Task.Yield();
        Assert.Equal([@"sign-in \AkariOS\|Graphics card settings|C:\Program Files\AkariOS\AkariOS-Native.exe|--gpu-sign-in|20"], t.Tasks.Calls);
        Assert.Empty(t.Dialogs.Asked);   // no overclock: not asked

        // the page again later: the picks come from the file
        Assert.Equal("Quiet", new GpuProfileStore(vm.Store.Path).Load().SignIn[p.Card.InstanceId]);

        // Use: tried as any settings are
        p.Power = 250;
        await Try(p);
        p.KeepCommand.Execute(null);
        await p.UseProfileCommand.ExecuteAsync(null);
        Assert.Equal((200, true), (_card.Power, p.Trying));
        p.KeepCommand.Execute(null);

        t.Dialogs.Answers.Enqueue("Delete");
        await p.DeleteProfileCommand.ExecuteAsync(null);
        Assert.Equal((null, GpuPanel.Nothing, 0), (p.Profile, p.SignIn, vm.Store.Profiles.Count));
        Assert.Equal(@"unregister \AkariOS|Graphics card settings", t.Tasks.Calls[^1]);
        Assert.Equal(200, _card.Power);   // the settings in force stay
    }

    [Fact]
    public async Task The_fans_are_set_with_the_other_settings_and_driver_defaults_hand_them_back()
    {
        var (_, vm, _) = Make();
        var p = vm.Cards[0];
        Assert.Equal((true, false, 30d, 60d), (p.HasFan, p.SetFan, p.FanMin, p.Fan));
        (p.SetFan, p.Fan) = (true, 75);
        await Try(p);
        p.KeepCommand.Execute(null);
        Assert.Equal((75, "Now: Fans at 75 %"), (_card.Fan, p.NowText));
        p.DefaultsCommand.Execute(null);
        Assert.Equal((null, false), (_card.Fan, p.SetFan));
    }

    [Fact]
    public async Task A_fan_curve_runs_in_its_own_process_and_driver_defaults_end_it()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        Assert.Equal((false, true, 35d), (p.CurveOn, p.FixedFanOpen, p.CurvePoints[0].Speed));
        p.CurvePoints[3].Speed = 90;
        p.UseCurveCommand.Execute(null);
        Assert.Equal((true, false, 1), (p.CurveOn, p.FixedFanOpen, t.FanStarts));
        Assert.Equal("40:35,55:50,70:70,85:90", vm.Store.Curves[p.Card.InstanceId]);
        Assert.StartsWith("sign-in ", t.Tasks.Calls[^1], StringComparison.Ordinal);

        // the curve runs the fans: tried settings leave them alone
        _card.Fan = 55;
        p.Power = 200;
        await Try(p);
        p.KeepCommand.Execute(null);
        Assert.Equal(55, _card.Fan);
        Assert.DoesNotContain("Fans", p.NowText, StringComparison.Ordinal);

        p.DefaultsCommand.Execute(null);
        Assert.False(p.CurveOn);
        Assert.Empty(vm.Store.Curves);
        Assert.StartsWith("unregister ", t.Tasks.Calls[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_overclock_at_sign_in_asks_first()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        p.Core = 50;
        t.Dialogs.Answers.Enqueue("Try them");
        await Try(p);
        p.KeepCommand.Execute(null);
        p.NewName = "Fast";
        p.SaveProfileCommand.Execute(null);
        p.SignIn = "Fast";   // declined
        await Task.Yield();
        Assert.Equal((GpuPanel.Nothing, 0), (p.SignIn, vm.Store.SignIn.Count));
        Assert.Empty(t.Tasks.Calls);
        t.Dialogs.Answers.Enqueue("Set at sign-in");
        p.SignIn = "Fast";
        await Task.Yield();
        Assert.Equal("Fast", vm.Store.SignIn[p.Card.InstanceId]);
        Assert.Single(t.Tasks.Calls);
    }

    [Fact]
    public void Sign_in_settings_turned_off_by_themselves_say_so()
    {
        var store = new GpuProfileStore(Path.Combine(_h.Dir, "gpu-profiles.json"));
        store.Load().TurnOff(GpuSignIn.StoppedText);
        var t = _h.Make(AppHarness.Fixtures());
        var vm = t.GraphicsPage(new GpuTryMarker(MarkerPath), store);
        Assert.Equal((true, GpuSignIn.StoppedText), (vm.HasTurnedOff, vm.TurnedOff));
        vm.HasTurnedOff = false;
        Assert.Equal("", vm.TurnedOff);
    }

    [Fact]
    public async Task Without_an_answer_the_earlier_settings_are_back()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        p.Power = 200;
        await Try(p);
        for (var i = 1; i < GraphicsViewModel.TrySeconds; i++) t.Timers.Tick();
        Assert.Equal((200, 1), (_card.Power, p.Seconds));
        t.Timers.Tick();
        Assert.Equal((250, false, false, 250d), (_card.Power, p.Trying, vm.IsBusy, p.Power));
        Assert.False(File.Exists(MarkerPath));
        // again: from the same start
        p.Power = 180;
        await Try(p);
        p.BackCommand.Execute(null);
        Assert.Equal(250, _card.Power);
    }

    [Fact]
    public async Task Overclocking_asks_first_and_once()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        p.Core = 100;
        await Try(p);   // declined
        Assert.Equal((0, false), (_card.Core, vm.IsBusy));
        Assert.Empty(_card.Calls);
        Assert.False(File.Exists(MarkerPath));
        t.Dialogs.Answers.Enqueue("Try them");
        await Try(p);
        Assert.Equal(100, _card.Core);
        p.KeepCommand.Execute(null);
        p.Core = 120;
        await Try(p);
        Assert.Equal((120, 2), (_card.Core, t.Dialogs.Asked.Count));
    }

    [Fact]
    public async Task A_refused_setting_changes_nothing_and_says_why()
    {
        var (_, vm, _) = Make();
        var p = vm.Cards[0];
        _card.Once.Add("memory");
        (p.Power, p.Memory) = (200, -100);
        await Try(p);
        Assert.Equal((250, 0, false, false), (_card.Power, _card.Memory, p.Trying, vm.IsBusy));
        Assert.Contains("refused", p.Error);
        Assert.False(File.Exists(MarkerPath));
    }

    [Fact]
    public async Task Closing_the_window_puts_the_earlier_settings_back()
    {
        var (t, vm, _) = Make();
        vm.Cards[0].Power = 200;
        await Try(vm.Cards[0]);
        var guard = new ClosingGuard(t.Shell, t.Downloads, t.Catalogue, t.Dialogs, vm);
        Assert.False(await guard.CanCloseAsync());   // Wait
        Assert.Equal(200, _card.Power);
        t.Dialogs.Answers.Enqueue("Close anyway");
        Assert.True(await guard.CanCloseAsync());
        Assert.Equal(250, _card.Power);
        Assert.False(File.Exists(MarkerPath));
    }

    [Fact]
    public async Task Settings_that_do_not_come_back_leave_the_marker()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        p.Power = 200;
        await Try(p);
        _card.Refuse.Add("power");
        p.BackCommand.Execute(null);
        Assert.Contains("Restart the PC", p.Error);
        Assert.True(File.Exists(MarkerPath));
        Assert.False(vm.IsBusy);
        // the next start says so, and the defaults clear it
        _card.Refuse.Clear();
        var next = t.GraphicsPage(new GpuTryMarker(MarkerPath));
        next.OnNavigatedTo(null);
        Assert.True(next.LeftOpen);
        next.Cards[0].DefaultsCommand.Execute(null);
        Assert.Equal((250, false, false), (_card.Power, next.LeftOpen, File.Exists(MarkerPath)));
    }

    [Fact]
    public void Nothing_is_set_by_opening_the_page_or_after_a_left_marker()
    {
        Directory.CreateDirectory(_h.Dir);
        File.WriteAllText(MarkerPath, "x");
        var (_, vm, _) = Make();
        Assert.True(vm.LeftOpen);
        Assert.Empty(_card.Calls);
    }

    [Fact]
    public async Task While_a_run_changes_the_pc_nothing_is_tried()
    {
        var (t, vm, _) = Make();
        t.Shell.Locked = true;
        vm.Cards[0].Power = 200;
        await Try(vm.Cards[0]);
        Assert.Empty(_card.Calls);
        Assert.True(vm.Cards[0].HasError);
    }

    [Fact]
    public async Task Restarting_the_card_asks_then_reads_everything_again()
    {
        var (t, vm, nvml) = Make();
        await vm.Cards[0].RestartCommand.ExecuteAsync(null);
        Assert.Empty(t.Tools.Calls);
        t.Dialogs.Answers.Enqueue("Restart card");
        await vm.Cards[0].RestartCommand.ExecuteAsync(null);
        Assert.Equal([@"restart PCI\VEN_10DE&DEV_2F04\1"], t.Tools.Calls);
        Assert.Equal((1, 1, false), (nvml.Resets, vm.Cards.Count, vm.IsBusy));
        Assert.Contains("Graphics card restarted: GeForce RTX 5070", t.Toasts);
        // pnputil refuses
        t.Tools.Answer = new ExeResult(5, "Access is denied.");
        t.Dialogs.Answers.Enqueue("Restart card");
        await vm.Cards[0].RestartCommand.ExecuteAsync(null);
        Assert.Equal("Access is denied.", vm.Cards[0].Error);
    }

    [Fact]
    public async Task During_a_try_no_other_change_starts()
    {
        var (t, vm, _) = Make();
        var p = vm.Cards[0];
        p.Power = 200;
        await Try(p);
        var calls = _card.Calls.Count;
        p.Power = 190;
        await Try(p);
        p.DefaultsCommand.Execute(null);
        await p.RestartCommand.ExecuteAsync(null);
        Assert.Equal(calls, _card.Calls.Count);
        Assert.Empty(t.Tools.Calls);
    }
}
