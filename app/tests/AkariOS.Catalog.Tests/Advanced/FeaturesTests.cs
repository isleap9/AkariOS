using System.Text.Json;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Advanced;

/// <summary>Advanced/Features (winutil W2) against their PowerShell blocks (Oracle/Invoke-TweakBlocks.ps1): the same
/// States, the same features and capabilities turned on or off (with the same Windows source), the same services, task,
/// registry values and console lines, the same failures.</summary>
public sealed class FeaturesTests : IDisposable
{
    private string ProgramData => _h.Engine.Services.ProgramData;
    public void Dispose() => _h.Dispose();
    private readonly TweakHarness _h = new();
    private const string ServicesRoot = @"HKLM:\SYSTEM\CurrentControlSet\Services";
    private const string Ssh = "OpenSSH.Server~~~~0.0.1.0";


    /// <summary>A service on the PC: its start type for Get-AkariServices / One, and its key for Set-AkariServiceStart.</summary>
    private void Service(string name, string start)
    {
        _h.Services.Installed[name] = start;
        _h.Set($@"{ServicesRoot}\{name}", "Start", ServiceLists.StartValue(start).Start, "DWord");
    }

    private static string Starts(params (string Name, string Start)[] s) => s.Length == 0 ? ";" : string.Join(";", s.Select(x => $"{x.Name}={x.Start}"));

    private string Normal(string line) => line.Replace(ProgramData, "%ProgramData%", StringComparison.OrdinalIgnoreCase);

    /// <summary>The PowerShell console lines, in order, one after the other in the C# log.</summary>
    private void AssertLogged(IReadOnlyList<string> ps)
    {
        var want = ps.Where(l => l.StartsWith("log ", StringComparison.Ordinal)).Select(l => l[4..]).ToList();
        var cs = _h.Log.Lines.Select(Normal).ToList();
        if (want.Count == 0) return;
        var at = cs.IndexOf(want[0]);
        Assert.True(at >= 0, $"not logged: {want[0]}");
        Assert.Equal(want, cs.Skip(at).Take(want.Count).ToList());
    }

    /// <summary>What the block did that C# records (each fake keeps its own order, the log checks the whole order):
    /// features, capabilities, service starts and stops, the task and the keys file, sorted.</summary>
    private static List<string> PsDid(IEnumerable<string> lines) =>
        Of(lines, "feature", "capability", "servicecontrol", "dailytask", "unregistertask", "adminacl").Order(StringComparer.Ordinal).ToList();

    private List<string> CsDid() => _h.Drivers.Dism
        .Concat(_h.Services.Calls.Where(c => c.StartsWith("control ", StringComparison.Ordinal)).Select(c => $"servicecontrol {c[8..]}"))
        .Concat(_h.Tasks.Daily.Select(d => $"dailytask {d}"))
        .Concat(_h.Tasks.Unregistered.Select(t => $"unregistertask {t.Folder}\\|{t.Name}"))
        .Concat(_h.Acl.Made.Select(p => $"adminacl {Normal(p)}"))
        .Order(StringComparer.Ordinal).ToList();

    /// <summary>The services' start types the block left (its last "servicestart" for each) are in the test key.</summary>
    private void AssertStarts(IEnumerable<string> ps)
    {
        var last = new Dictionary<string, string>();
        foreach (var p in Of(ps, "servicestart").Select(l => l.Split(' '))) last[p[1]] = p[2];
        foreach (var (name, start) in last)
            Assert.True(Equals((uint)ServiceLists.StartValue(start).Start, _h.Get($@"{ServicesRoot}\{name}", "Start")), $"{name}'s start type");
    }

    private void AssertSame(IReadOnlyList<string> ps, Outcome o, OutcomeKind ok)
    {
        if (ps.Count > 0 && ps[^1].StartsWith("throw ", StringComparison.Ordinal))
            Assert.Equal((OutcomeKind.Failed, ps[^1][6..]), (o.Kind, o.Message));
        else Assert.Equal(ok, o.Kind);
        Assert.Equal(PsDid(ps), CsDid());
        AssertStarts(ps);
        AssertLogged(ps);
    }

    private const string Config = @"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Configuration Manager";

    [Fact]
    public void The_real_file_guard_never_runs_in_a_test() => Assert.Throws<InvalidOperationException>(() => new FileAcl());
}
