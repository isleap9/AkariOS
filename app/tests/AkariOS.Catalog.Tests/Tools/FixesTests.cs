using AkariOS.Core.Runs;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Tools;

/// <summary>Tools/Fixes (winutil's Fixes, W1) against their PowerShell blocks: the same programs and exit codes, the
/// same services, registry values and files, the same console lines.</summary>
public sealed partial class ToolsTests
{
    private static readonly string[] UpdateServices = ["BITS", "wuauserv", "appidsvc", "cryptsvc"];

    // winutil W4 (Tools/Setup): one "winget upgrade --all"
}
