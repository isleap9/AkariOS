using System.Text.Json;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Advanced;

/// <summary>The services-*-off Toggles against their PowerShell blocks (Oracle/Invoke-TweakBlocks.ps1), on a test key and
/// fakes: the same services disabled and stopped, the same start types back.</summary>
public sealed class ServiceSwitchTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    private const string Root = @"HKLM:\SYSTEM\CurrentControlSet\Services";


    // servicestart <name> <type>, in order
    private static List<(string Name, string Type)> Starts(IEnumerable<string> lines) =>
        Of(lines, "servicestart").Select(l => l.Split(' ')).Select(p => (p[1], p[2])).ToList();

    private IEnumerable<string> Control() => _h.Services.Calls.Where(c => c.StartsWith("control ", StringComparison.Ordinal));

}
