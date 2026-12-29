using System.Text.Json;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Tests.Apps;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Tools;

/// <summary>
/// Section Tools (N8) against their PowerShell blocks (Oracle/Invoke-TweakBlocks.ps1, -Logs): the same pages, programs,
/// downloads, console lines and files, each side in its own copy of the folders.
/// </summary>
public sealed partial class ToolsTests : IDisposable
{
    private readonly TweakHarness _h = new();
    private readonly AppRoots _cs;
    private readonly AppRoots _ps;

    public ToolsTests()
    {
        var s = _h.Engine.Services;
        // the user's Local AppData two folders down, so LocalLow next to it stays inside each side's profile
        _cs = new AppRoots(s.Windows, s.ProgramFiles, s.ProgramFilesX86, s.ProgramData, s.Public, _h.Folder(@"User\AppData\Local"), s.LocalAppData);
        _ps = new AppRoots(_h.Folder("ps-Windows"), _h.Folder("ps-pf"), _h.Folder("ps-pf86"), _h.Folder("ps-data"), _h.Folder("ps-public"),
            _h.Folder(@"ps-user\AppData\Local"), _h.Folder("ps-local"));
        const string folders = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";
        foreach (var n in new[] { "Local AppData", "{374DE290-123F-4565-9164-39C4925E467B}" }) _h.Set(folders, n, _cs.User, "String");
        // Windows' own Temp folder is always there
        foreach (var w in new[] { _cs.Windows, _ps.Windows }) Directory.CreateDirectory(Path.Combine(w, "Temp"));
    }

    public void Dispose() => _h.Dispose();


    /// <summary>What C# started: "open &lt;uri&gt;" (the launcher) or "run &lt;program&gt;|&lt;args&gt;" (not waited for), as %Root%.</summary>
    private List<string> Started() =>
        _h.Launcher.Opened.Select(u => $"open {u}")
            .Concat(_h.Exe.Full.Select(f => f.Split('|')).Select(f => $"run {_cs.Vars(f[0])}|{_cs.Vars(f[1])}|{f[2]}"))
            .ToList();

    private void Files(params string[] files)
    {
        foreach (var f in files) { _cs.Add(f); _ps.Add(f); }
    }

    /// <summary>What the PowerShell block did that the C# fakes record, as comparable lines, sorted: "open &lt;uri&gt;",
    /// "start &lt;program&gt;|&lt;args&gt;" (not waited for), "run …" (waited for), "download", "shortcut", "web", "winget",
    /// "appx", "clipboard".</summary>
    private List<string> PsDid(IEnumerable<string> lines) => lines.Select(l =>
    {
        var (kind, rest) = (l.Split(' ', 2)[0], l.Split(' ', 2).ElementAtOrDefault(1) ?? "");
        return kind switch
        {
            // System32 tools the blocks name bare (C# runs them from System32): msiexec waited for, rundll32 too
            "run" or "exe" when rest.StartsWith("msiexec.exe|", StringComparison.Ordinal) || rest.StartsWith("rundll32.exe|", StringComparison.Ordinal) =>
                $@"run %SystemRoot%\System32\{_ps.Vars(rest)}",
            "open" when rest.StartsWith("https:", StringComparison.Ordinal) || rest.StartsWith("ms-settings:", StringComparison.Ordinal) => l,
            "open" => $"start {_ps.Vars(rest)}|",
            "run" => $"start {_ps.Vars(rest)}",
            "exe" => $"run {_ps.Vars(rest)}",
            "download" or "shortcut" or "web" or "webtext" or "winget" or "appx" => $"{kind} {_ps.Vars(rest)}",
            _ => null,
        };
    }).OfType<string>().Order(StringComparer.Ordinal).ToList();

    private List<string> CsDid() => _h.Launcher.Opened.Select(u => $"open {u}")
        // Invoke-AkariExe's lines join the arguments with spaces: the quotes ExeArgs adds (as 5.1 does) left out
        .Concat(_h.Exe.Full.Select(f => f.Split('|')).Select(f => $"{(f[2] == "True" ? "run" : "start")} {_cs.Vars(f[0])}|{_cs.Vars(f[1]).Replace("\"", "")}"))
        .Concat(_h.Downloads.Saved.Select(s => $"download {_cs.Vars(s)}"))
        .Concat(_h.Shortcuts.Made.Select(s => $"shortcut {Path.GetFileNameWithoutExtension(s.Key)}|{_cs.Vars(s.Value)}"))
        .Concat(_h.Http.Saved.Select(s => $"web {_cs.Vars(s)}"))
        .Concat(_h.Http.Read.Select(s => $"webtext {s}"))
        .Concat(_h.Winget.Installs)
        .Concat(_h.Appx.Calls.Select(_cs.Vars))
        .Order(StringComparer.Ordinal).ToList();

    [Fact]
    public void The_real_tool_parts_never_run_in_a_test()
    {
        Assert.Throws<InvalidOperationException>(() => new WevtutilExe());
        Assert.Throws<InvalidOperationException>(() => new CleanMgrExe());
        Assert.Throws<InvalidOperationException>(() => new PnpUtilExe());
        Assert.Throws<InvalidOperationException>(() => new Clipboard());
        Assert.Throws<InvalidOperationException>(() => new ShutdownExe());
        Assert.Throws<InvalidOperationException>(() => new WmiHardware());
    }

    /// <summary>The block's own last words ("said …") were logged by the C# side too.</summary>
    private void AssertSaid(List<string> ps)
    {
        var said = ps.Single(l => l.StartsWith("said ", StringComparison.Ordinal))[5..];
        Assert.Contains(said, _h.Log.Lines);
    }

    private const string Caches = @"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches";

    private List<string> Tree(AppRoots r) => Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(Path.GetDirectoryName(r.User))!, "*", SearchOption.AllDirectories)
        .Select(e => e[Path.GetDirectoryName(Path.GetDirectoryName(r.User))!.Length..]).Concat(r.Tree()).Order(StringComparer.OrdinalIgnoreCase).ToList();

}
