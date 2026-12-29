using System.Text.Json;
using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.OneClick.Finish;
using AkariOS.Catalog.Tests.Apps;
using Microsoft.Win32;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.OneClick;

/// <summary>
/// One-click's own steps and the two Tools Actions the AkariOS preset runs (N7) against their PowerShell blocks
/// (Oracle/Invoke-TweakBlocks.ps1): the same programs, downloads, registry writes and restore points, and the same
/// files left in each side's own copy of the folders.
/// </summary>
public sealed class OneClickTests : IDisposable
{
    private readonly TweakHarness _h = new();
    private readonly AppRoots _cs;
    private readonly AppRoots _ps;

    public OneClickTests()
    {
        var s = _h.Engine.Services;
        _cs = new AppRoots(s.Windows, s.ProgramFiles, s.ProgramFilesX86, s.ProgramData, s.Public, _h.Folder("User"), s.LocalAppData);
        _ps = new AppRoots(_h.Folder("ps-Windows"), _h.Folder("ps-pf"), _h.Folder("ps-pf86"), _h.Folder("ps-data"), _h.Folder("ps-public"), _h.Folder("ps-user"), _h.Folder("ps-local"));
        const string folders = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";
        _h.Set(folders, "AppData", _cs.User, "String");
    }

    public void Dispose()
    {
        // DDU's settings file is left read only, as the blocks leave it
        foreach (var f in Directory.EnumerateFiles(_h.Dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        _h.Dispose();
    }

    private void Files(params string[] files)
    {
        foreach (var f in files) { _cs.Add(f); _ps.Add(f); }
    }


    private List<string> CsDid() => _h.Exe.Full.Select(f => f.Split('|')).Select(f => $"run {_cs.Vars(f[0])}|{_cs.Vars(f[1])}")
        .Concat(_h.Downloads.Saved.Select(s => $"download {_cs.Vars(s)}"))
        .Concat(_h.Restore.Made.Select(d => $"restorepoint {d}"))
        .Order(StringComparer.Ordinal).ToList();

    private Outcome Apply(string id) => _h.Run(id, TweakMode.Apply);

    // a registry whose one policy key refuses writes until TrustedInstaller runs
    private sealed class RefusingPaths(IRegistryPaths inner) : IRegistryPaths
    {
        public bool Allow { get; set; }
        public RegKeyPath Resolve(string path) =>
            !Allow && path.Equals(@"HKLM:\SOFTWARE\AkariRegDenied", StringComparison.OrdinalIgnoreCase)
                ? throw new ArgumentException("Access denied")
                : inner.Resolve(path);
    }

    [Fact]
    public void Reg_reg_writes_a_refused_policy_key_as_trustedinstaller()
    {
        const string tweakPath = @"HKLM:\SOFTWARE\AkariRegDenied";
        var files = new MemorySourceFiles().Add("src/OneClick/reg.reg",
            "Windows Registry Editor Version 5.00\n\n[HKEY_LOCAL_MACHINE\\SOFTWARE\\AkariRegDenied]\n\"V\"=dword:00000001\n");
        using var key = new TestKey();
        var paths = new RefusingPaths(key.Paths);
        var reg = new RegistryEngine(paths, _h.Trusted);
        _h.Trusted.OnRun = () => paths.Allow = true;
        var ctx = new TweakContext(reg, _h.Pc, files, _h.Log, _h.Engine.Services);
        new ImportRegFile().Apply(_h.Tweak("oneclick-registry"), ctx, null);
        Assert.Equal(1u, reg.GetValue(tweakPath, "V"));
        Assert.Equal(1, _h.Trusted.Runs);
    }

    private const string Tree = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree";

    // what the registry engine reads back for a .reg value
    private static object? Expected(RegFileValue v) => v.Kind switch
    {
        RegistryValueKind.ExpandString => Environment.ExpandEnvironmentVariables((string)v.Data!),
        _ => v.Data,
    };

    private static string Norm(string s) => s.Replace("\r\n", "\n").TrimEnd();
}
