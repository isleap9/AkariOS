using System.Text.Json;
using System.Text.RegularExpressions;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Hardware.Graphics;

namespace AkariOS.Catalog.Tests.Hardware;

/// <summary>Hardware › Graphics (g8) on a test key and fakes: per-GPU values, the NVIDIA profile through Profile
/// Inspector, AMD Software. Each Detect, registry write and tool call is compared with the PowerShell blocks run with
/// recorders on the same test key and folders (Oracle/Invoke-TweakBlocks.ps1).</summary>
public sealed class GraphicsTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    private static readonly string[] Gpus = ["AMD|0000", "AMD|0001", "NVIDIA|0002", "NVIDIA|0003", "Intel|0004"];
    private static readonly string[] Devices = [@"PCI\VEN_1002&DEV_73BF&SUBSYS_0E3A1002&REV_C1\4&1", @"PCI\VEN_10DE&DEV_2684&SUBSYS_16F110DE&REV_A1\4&2"];

    private static string GpuPath(string key) => $@"{MachineInfo.GpuClass}\{key}";

    public GraphicsTests()
    {
        _h.Pc.Gpus = Gpus.Select(g => g.Split('|')).Select(p => new Gpu(GpuPath(p[1]), $"{p[0]} card", p[0])).ToList();
        _h.Pc.GpuDevices = Devices;
        // a PC's adapter keys always exist (Get-AkariGpus found them there); the MSI keys only once something wrote them
        foreach (var g in _h.Pc.Gpus) _h.Engine.Registry.CreateKey(g.Path);
    }


    private static List<string> Lines(JsonElement e, string id, string block) => BlockLines.Lines(e, id, block);

    private static string Result(JsonElement e, string id) => BlockLines.Result(e, id);

    private void AssertWrites(IReadOnlyList<string> ps) => BlockLines.AssertWrites(_h, ps);


    [Fact]
    public void Every_graphics_tweak_is_native_now() => Assert.All(
        TweakHarness.All.Where(t => t.Section == "Hardware" && t.Category == "Graphics"),
        t => Assert.Null(Runner.NotNative(_h.Tweak(t.Id))));

    [Fact]
    public void The_download_url_is_the_powershell_apps()
    {
        var text = File.ReadAllText(Path.Combine(Repo.Src, "Core", "AppSetup.ps1"));
        var url = AkariFiles.Url;
        Assert.Equal(Regex.Match(text, @"\$AkariFilesUrl = '([^']+)'").Groups[1].Value, url);
    }

    [Fact]
    public void Open_display_opens_the_settings_page()
    {
        Assert.Equal(OutcomeKind.Applied, _h.Run("graphics-open-display", TweakMode.Apply).Kind);
        Assert.Equal(["ms-settings:display"], _h.Launcher.Opened);
    }

    // a file of the driver's profile store with the Mark of the Web
    private string BlockedDrsFile()
    {
        var f = Path.Combine(_h.Folder(@"ProgramData\NVIDIA Corporation\Drs\sub"), "nvdrsdb0.bin");
        File.WriteAllText(f, "x");
        File.WriteAllText($"{f}:Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3");
        Assert.True(File.Exists($"{f}:Zone.Identifier"));
        return f;
    }

    private static readonly string TweakFiles = Path.Combine(Repo.Src, "Tweaks", "Hardware", "Graphics", "Files");

    // the PowerShell block's tool lines, as the C# fakes record them: the .nip from the Files folder it was written to
    private List<string> ToolLines(IEnumerable<string> ps) => ps.Where(l => l.Split(' ')[0] is "download" or "shortcut" or "run" or "unblock")
        .Select(l => l.Replace(TweakFiles, _h.Folder("Files"), StringComparison.OrdinalIgnoreCase)).ToList();

    private List<string> CsToolLines(string drsFile, bool unblocked)
    {
        var lines = new List<string>();
        if (unblocked) lines.Add($"unblock {Path.GetRelativePath(_h.Folder("ProgramData"), drsFile)}");
        lines.AddRange(_h.Downloads.Saved.Select(s => $"download {s}"));
        lines.AddRange(_h.Shortcuts.Made.Select(m => $"shortcut {Path.GetFileNameWithoutExtension(m.Key)}|{m.Value}"));
        var exe = ProfileInspector.Exe(_h.Engine.Context);
        lines.AddRange(_h.Exe.Runs.Select(r => $"run {exe}|{r[(Path.GetFileName(exe).Length + 1)..]}"));
        return lines;
    }

    [Fact]
    public void Gpu_tweaks_with_no_adapter_of_their_vendor_read_unknown()
    {
        _h.Pc.Gpus = [];
        _h.Pc.GpuDevices = [];
        string[] ids = ["graphics-amd-ulps-off", "graphics-hdcp-off", "graphics-p0-state", "graphics-intel-settings", "graphics-msi-mode"];
        foreach (var id in ids) Assert.Equal(TweakState.Unknown, _h.State(id));
    }

}
