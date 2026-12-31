using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>
/// The lite setup script's reserved storage off (DISM /Set-ReservedStorageState /State:Disabled). When Windows Update
/// is using reserved storage DISM refuses with 0x800F0975; that is expected, so the step is skipped instead of failing
/// the run (the script prints the same error and carries on).
/// </summary>
[TweakCode("lite-reserved-storage")]
public sealed class LiteReservedStorage : ITweakCode
{
    public const int InUse = unchecked((int)0x800F0975);

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var dism = TweakServices.Need(c.Services.Dism, "DISM");
        var code = dism.Exe("/Online", "/Set-ReservedStorageState", "/State:Disabled");
        if (code == 0) return;
        if (code == InUse) throw new SkippedException("reserved storage is in use by Windows Update; try again after the update finishes");
        throw new InvalidOperationException($"DISM could not disable reserved storage (0x{code:X8})");
    }
}
