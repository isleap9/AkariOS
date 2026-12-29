using System.Text.Json;
using AkariOS.Core.Runs;
using AkariOS.Core.Tests;
using AkariOS.Core.Tweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests;

/// <summary>winutil W3's script-block Tweaks outside Network (the Store's search database, the Logitech assistant,
/// reserved storage, the component cleanup) against their PowerShell blocks (Oracle/Invoke-TweakBlocks.ps1): the same
/// States, deny rules, processes stopped, files deleted and DISM calls.</summary>
public sealed class WinutilTests : IDisposable
{
    private readonly TweakHarness _h = new();
    private const string Store = "apps-store-no-search-ads";
    private const string Logi = "update-block-logitech-assistant";
    private const string StoreDb = @"Packages\Microsoft.WindowsStore_8wekyb3d8bbwe\LocalState\store.db";

    public void Dispose() => _h.Dispose();

    // ---- the Store's search database (the real user's Local AppData)

    private string Local()
    {
        var p = _h.Folder(@"User\AppData\Local");
        _h.Set(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "Local AppData", p, "String");
        return p;
    }



    // ---- DISM: reserved storage and the component store

    private const string Reserved = "system-reserved-storage-off";
    private const string Components = "tools-component-cleanup";


    [Theory]
    [InlineData("Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nImage Version: 10.0.26100.2033\r\n\r\nReserved storage is enabled.\r\nThe operation completed successfully.\r\n", "Enabled")]
    [InlineData("Reserved storage is disabled.\r\n", "Disabled")]
    [InlineData("Error: 87\r\n\r\nThe get-reservedstoragestate option is unknown.\r\n", null)]
    public void Dism_text_says_reserved_storages_state(string output, string? want) => Assert.Equal(want, Core.Apps.DismApi.ReservedStateOf(output));
}
