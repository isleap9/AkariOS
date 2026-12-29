using System.Text.Json;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Customize.Apps;

namespace AkariOS.Catalog.Tests.Customize;

/// <summary>Customize › Apps (g6) on a test key, a temp user folder and fakes: the Store apps' settings hives through
/// the fake IAppSettings, Windows Terminal's settings.json as a file. Compared with the PowerShell blocks run with
/// recorders (Oracle/Invoke-TweakBlocks.ps1: Read- / Import-AkariAppSettings recorded, the real
/// Get-AkariAppSettingState, Stop-Process / Start-Process / Start-Sleep stand-ins) on the same user folder.</summary>
public sealed class AppsTests : IDisposable
{
    private readonly TweakHarness _h = new();
    private readonly string _local;

    public void Dispose() => _h.Dispose();

    // notepad-settings last: its Revert deletes Notepad's settings file, which the badges Tweak needs
    private static readonly string[] HiveIds =
        ["apps-app-actions-off", "apps-notepad-no-new-badges", "apps-photos-no-delete-warning", "apps-store-settings", "apps-notepad-settings"];

    private const string Terminal = "apps-terminal-no-close-tabs-warning";

    public AppsTests()
    {
        _local = _h.Folder(@"User\Local");
        _h.Set(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "Local AppData", _local, "String");
    }

    private string Dat(string id) => AppSettings.Dat(_local, AppHive.Family(_h.Tweak(id)));

    private void MakeDats()
    {
        foreach (var id in HiveIds)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Dat(id))!);
            File.WriteAllText(Dat(id), "");
        }
    }


    private static List<string> Lines(JsonElement e, string id, string block, string prefix) =>
        e.GetProperty(id).GetProperty(block).EnumerateArray().Select(l => l.GetString()!)
            .Where(l => l.StartsWith(prefix, StringComparison.Ordinal)).Select(l => l[prefix.Length..]).ToList();

    private static string Hex(byte[] b) => string.Join(",", b.Select(x => x.ToString("x2")));

    // an import as reg.exe reads it: the family, then each value's key, name and bytes (or "-" deleted). The
    // PowerShell app-actions block joins its value lines with spaces (its + runs before -join): a space before the
    // second and third lines, which the C# text doesn't have.
    private static string Imported(string import)
    {
        var (family, text) = (import.Split('|', 2)[0], import.Split('|', 2)[1]);
        var values = RegReader.Parse(text).Keys.SelectMany(k => k.Values.Select(v => $"{k.Path}|{v.Name}|{(v.Delete ? "-" : Hex(v.Raw ?? (byte[])v.Data!))}"));
        return family + " " + string.Join(" ; ", values);
    }

    [Fact]
    public void A_change_reads_back_as_its_state()
    {
        MakeDats();
        foreach (var id in HiveIds.Where(i => i != "apps-notepad-settings"))
        {
            Assert.Equal(TweakState.Default, _h.State(id));
            _h.Run(id, TweakMode.Apply);
            Assert.Equal(TweakState.Optimized, _h.State(id));
            var o = _h.Run(id, TweakMode.Revert);
            Assert.True(_h.State(id) == TweakState.Default, $"{id}: {o.Kind} {o.Message}");
        }
    }

    [Fact]
    public void App_actions_have_nothing_to_change_while_the_shell_has_no_settings_file()
    {
        Assert.Equal(OutcomeKind.Applied, _h.Run("apps-app-actions-off", TweakMode.Apply).Kind);
        Assert.Empty(_h.Apps.Imports);
        Assert.Contains(_h.Log.Lines, l => l.Contains("nothing to change", StringComparison.Ordinal));
    }

    [Fact]
    public void A_hive_the_app_holds_fails_with_the_blocks_own_message()
    {
        MakeDats();
        var held = AppHive.Family(_h.Tweak("apps-photos-no-delete-warning"));
        _h.Apps.Held.Add(held);
        // a held hive reads as Unknown, so the Runner goes ahead
        var o = _h.Run("apps-photos-no-delete-warning", TweakMode.Apply);
        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Contains("the Photos app's settings could not be opened (close Photos", o.Message);
    }

    // ---- Windows Terminal

    private string TerminalFile => Path.Combine(_local, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json");

    [Fact]
    public void Terminal_is_unknown_without_a_settings_file_and_its_change_writes_the_file()
    {
        Assert.Equal(TweakState.Unknown, _h.State(Terminal));
        Assert.Equal(OutcomeKind.Failed, _h.Run(Terminal, TweakMode.Apply).Kind);

        Directory.CreateDirectory(Path.GetDirectoryName(TerminalFile)!);
        File.WriteAllText(TerminalFile, "{\n    \"x\": 1\n}\n");
        Assert.Equal(TweakState.Default, _h.State(Terminal));
        Assert.Equal(OutcomeKind.Applied, _h.Run(Terminal, TweakMode.Apply).Kind);
        Assert.Equal("{\n    \"confirmCloseAllTabs\": false,\n    \"x\": 1\n}\n", File.ReadAllText(TerminalFile));
        Assert.Equal(TweakState.Optimized, _h.State(Terminal));
        var r = _h.Run(Terminal, TweakMode.Revert);
        Assert.True(r.Kind == OutcomeKind.Reverted, $"{r.Kind} {r.Message}");
        Assert.Equal("{\n    \"x\": 1\n}\n", File.ReadAllText(TerminalFile));
    }
}
