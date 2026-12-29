using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Gaming;

/// <summary>gaming-system-restore: System Protection for the system drive off (Optimized) or on (Default).</summary>
[TweakCode("gaming-system-restore")]
public sealed class SystemRestoreProtection : ITweakCode
{
    private static ISystemRestore Restore(TweakContext c) => TweakServices.Need(c.Services.SystemRestore, "System Restore");

    public TweakState Detect(Tweak tweak, TweakContext c) =>
        Restore(c).IsEnabledForSystemDrive() ? TweakState.Default : TweakState.Optimized;

    public void Apply(Tweak tweak, TweakContext c, object? value) => Restore(c).DisableProtection();

    public void Revert(Tweak tweak, TweakContext c, object? value) => Restore(c).EnableProtection();
}
