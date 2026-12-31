using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's USB selective suspend off on the active power plan.</summary>
[TweakCode("lite-usb-suspend")]
public sealed class LiteUsbSuspend : ITweakCode
{
    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var cfg = TweakServices.Need(c.Services.PowerCfg, "powercfg");
        cfg.Run("/setacvalueindex", "SCHEME_CURRENT", "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", "0");
        cfg.Run("/setactive", "SCHEME_CURRENT");
    }
}
