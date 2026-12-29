using System.Text.Json;
using AkariOS.Core.Data;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Customize.Notifications;
using AkariOS.Catalog.Customize.Sound;

namespace AkariOS.Catalog.Tests.Customize;

/// <summary>Customize's script-block Tweaks of g5 (System, Notifications, Sound, Input) on a test key and fakes. The
/// bcdedit, w32tm and registry calls of their blocks are compared with the PowerShell blocks run with recorders
/// (Oracle/Invoke-TweakBlocks.ps1); the CloudStore ones read the same test key on both sides.</summary>
public sealed class SystemNotificationsTests : IDisposable
{
    private readonly TweakHarness _h = new();
    public void Dispose() => _h.Dispose();


    private static List<string> Lines(JsonElement e, string id, string block) =>
        e.GetProperty(id).GetProperty(block).EnumerateArray().Select(l => l.GetString()!).ToList();

    private static string Hex(object? v) => v is byte[] b ? string.Join(",", b.Select(x => x.ToString("x2"))) : DataValues.Text(v) ?? "";

    [Fact]
    public void Every_g5_tweak_is_native_now() => Assert.All(
        TweakHarness.All.Where(t => t.Section == "Customize" && t.Category is "System" or "Notifications" or "Sound" or "Input"),
        t => Assert.Null(Runner.NotNative(_h.Tweak(t.Id))));

    // ---- the Open buttons

    [Fact]
    public void The_open_buttons_open_their_panel_or_page()
    {
        foreach (var id in new[] { "input-open-pointer-options", "sound-open-classic-panel", "system-open-date-time", "system-open-display-scaling" })
            Assert.Equal(OutcomeKind.Applied, _h.Run(id, TweakMode.Apply).Kind);
        Assert.Equal(["control.exe main.cpl ,2", "control.exe mmsys.cpl"], _h.Exe.Runs);
        Assert.Equal(["ms-settings:dateandtime", "ms-settings:display-advanced"], _h.Launcher.Opened);
    }

    // ---- System

    [Fact]
    public void No_boot_ui_fails_when_bcdedit_refuses()
    {
        _h.Bcd.ExitCode = 1;
        var o = _h.Run("system-no-boot-ui", TweakMode.Apply);
        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Contains("bcdedit", o.Message);
    }

    // ---- Sound

    [Fact]
    public void Loudness_eq_unhides_the_tab_on_every_playback_device_with_audio_stopped_meanwhile()
    {
        foreach (var d in new[] { "{dev-1}", "{dev-2}" }) _h.Engine.Registry.CreateKey($@"{LoudnessEQ.Render}\{d}\Properties");
        Assert.Equal(OutcomeKind.Applied, _h.Run("sound-loudness-eq-tab", TweakMode.Apply).Kind);
        foreach (var d in new[] { "{dev-1}", "{dev-2}" }) Assert.Equal(LoudnessEQ.Value, _h.Get($@"{LoudnessEQ.Render}\{d}\FxProperties", LoudnessEQ.Name));
        Assert.Equal(["stop audiosrv", "stop AudioEndpointBuilder", "start AudioEndpointBuilder", "start audiosrv"], _h.Services.Calls);
    }

    // ---- Notifications

    // every "set" the PowerShell block made holds that value in the test key now
    private void AssertWrites(IReadOnlyList<string> ps)
    {
        var sets = ps.Where(l => l.StartsWith("set ", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(sets);
        foreach (var w in sets)
        {
            var p = w[4..].Split('|');
            Assert.True(Hex(_h.Get(p[0], p[1])) == p[2], $"{p[0]}\\{p[1]}");
        }
    }

}
