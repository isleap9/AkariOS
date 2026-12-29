using AkariOS.Core.Sources;
using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Optimize.Gaming;

namespace AkariOS.Catalog.Tests.Optimize;

/// <summary>The Gaming Tweaks with code that came from the native app (src/Tweaks), on a test key.</summary>
public sealed class NativeGamingTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    private static readonly Lazy<LoadResult> Embedded = new(() => BuiltInCatalog.Load(CatalogAssembly.Codes));

    private static Tweak Find(string id) => Embedded.Value.Tweaks.First(t => t.Id == id);

    [Fact]
    public void Auto_color_management_sets_every_display_and_goes_back_to_windows_deciding()
    {
        var t = Find("gaming-auto-color-management");
        var code = t.Code!;
        var c = _h.Engine.Context;
        Assert.True(t.Native);
        Assert.Equal(TweakState.Unknown, code.Detect(t, c));

        c.Registry.CreateKey($@"{AutoColorManagement.Store}\MON1");
        c.Registry.SetValue($@"{AutoColorManagement.Store}\MON2", "Other", 5, "DWord");
        Assert.Equal(TweakState.Default, code.Detect(t, c));

        code.Apply(t, c, null);
        Assert.Equal(1u, c.Registry.GetValue($@"{AutoColorManagement.Store}\MON1", "AutoColorManagementEnabled"));
        Assert.Equal(TweakState.Optimized, code.Detect(t, c));

        c.Registry.SetValue($@"{AutoColorManagement.Store}\MON2", "AutoColorManagementEnabled", 0, "DWord");
        Assert.Equal(TweakState.Custom, code.Detect(t, c));

        code.Revert(t, c, null);
        Assert.Null(c.Registry.GetValue($@"{AutoColorManagement.Store}\MON2", "AutoColorManagementEnabled"));
        Assert.Equal(5u, c.Registry.GetValue($@"{AutoColorManagement.Store}\MON2", "Other"));
        Assert.Equal(TweakState.Default, code.Detect(t, c));
    }

    [Fact]
    public void Auto_hdr_and_the_windowed_and_vrr_tweaks_share_one_value()
    {
        var c = _h.Engine.Context;
        const string path = @"HKCU:\Software\Microsoft\DirectX\UserGpuPreferences";
        c.Registry.SetValue(path, "DirectXUserGlobalSettings", "Unknown=7;", "String");
        foreach (var id in new[] { "gaming-auto-hdr", "gaming-windowed-optimizations", "gaming-vrr-optimizations-off" })
            c.Registry.Invoke(Find(id).Registry!, TweakMode.Apply, 26100);
        Assert.Equal("Unknown=7;AutoHDREnable=1;SwapEffectUpgradeEnable=1;VRROptimizeEnable=0;", c.Registry.GetValue(path, "DirectXUserGlobalSettings"));

        c.Registry.Invoke(Find("gaming-windowed-optimizations").Registry!, TweakMode.Revert, 26100);
        Assert.Equal("Unknown=7;AutoHDREnable=1;VRROptimizeEnable=0;", c.Registry.GetValue(path, "DirectXUserGlobalSettings"));
        Assert.Equal(TweakState.Optimized, c.Registry.State(Find("gaming-auto-hdr").Registry!, 26100));
    }
}
