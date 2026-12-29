using System.Text.Json;
using AkariOS.Core.Data;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Customize.ContextMenu;

namespace AkariOS.Catalog.Tests.Customize;

/// <summary>Customize › Context menu (g7) on a test key. The seven files that build their rows with code are checked by
/// the rows oracle (OptimizeTests, every RowsAreCode class); here the block Tweaks are compared with the PowerShell
/// blocks run with recorders (Oracle/Invoke-TweakBlocks.ps1), their key reads on the same test key.</summary>
public sealed class ContextMenuTests : IDisposable
{
    private const string Classes = @"HKLM:\SOFTWARE\Classes";
    public void Dispose() => _h.Dispose();
    private readonly TweakHarness _h = new();


    [Fact]
    public void Every_g7_tweak_is_native_now() => Assert.All(
        TweakHarness.All.Where(t => t.Section == "Customize" && t.Category == "Context menu"),
        t => Assert.Null(Runner.NotNative(_h.Tweak(t.Id))));

    [Fact]
    public void The_rows_check_covers_the_files_that_build_rows_with_code()
    {
        string[] ids = ["context-add-legacy-settings", "context-add-new-files", "context-add-powershell-cmd", "context-add-ps1-options",
            "context-add-run-as-admin", "context-add-take-ownership", "context-remove-extract-all"];
        Assert.All(ids, id => Assert.True(_h.Tweak(id).RowsAreCode && _h.Tweak(id).Code is not null, id));
    }

    [Fact]
    public void A_row_script_tweak_applies_and_reverts_its_rows()
    {
        const string id = "context-add-ps1-options";
        var rows = _h.Tweak(id).Code!.Rows(_h.Tweak(id), _h.Engine.Context);
        Assert.Contains(rows, r => r.Name == "CommandFlags" && DataValues.LooseEquals(r.Value, 0x20));
        Assert.Equal(TweakState.Default, _h.State(id));
        Assert.Equal(OutcomeKind.Applied, _h.Run(id, TweakMode.Apply).Kind);
        Assert.Equal(TweakState.Optimized, _h.State(id));
        Assert.Equal(OutcomeKind.Reverted, _h.Run(id, TweakMode.Revert).Kind);
        Assert.False(_h.Engine.Registry.KeyExists($@"{Classes}\SystemFileAssociations\.ps1\Shell\run_edit"));
    }

}
