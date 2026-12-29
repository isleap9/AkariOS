using AkariOS.Core.Catalog;
using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Power;

/// <summary>
/// power-ultimate-plan: creates a new power scheme named "AkariOS Power Plan" from Windows' Ultimate Performance
/// template (e9a42b02-...) with a normal generated GUID, then applies AkariOS's tuning (36 AC/DC values, four hidden
/// settings shown, Chrome and Discord kept from holding the screen on) to that copy and activates it. Windows' own
/// Ultimate Performance plan and every other plan are left untouched. Revert removes only the AkariOS plan.
/// </summary>
[TweakCode("power-ultimate-plan")]
public sealed class UltimatePlan : ITweakCode
{
    public static IReadOnlyList<(string Group, string Setting, string Value)> Tuned(Tweak t) => CatalogData.UltimateTuned;

    public static IReadOnlyList<string> HiddenSettings(Tweak t) => CatalogData.UltimateHidden;

    public static IReadOnlyList<string> Overridden(Tweak t) => CatalogData.UltimateProcesses;

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var active = new PowerPlanService(Power.Cfg(c)).ActivePlan();
        if (string.Equals(active?.Name, PowerPlanService.AkariName, StringComparison.OrdinalIgnoreCase)) return TweakState.Optimized;
        return string.Equals(active?.Guid, PowerPlanService.BalancedGuid, StringComparison.OrdinalIgnoreCase) ? TweakState.Default : TweakState.Custom;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var cfg = Power.Cfg(c);
        var plans = new PowerPlanService(cfg);
        var plan = plans.CreateOrUpdateAkariPlan();
        foreach (var k in HiddenSettings(tweak))
            c.Registry.SetValue($@"HKLM:\SYSTEM\ControlSet001\Control\Power\PowerSettings\{k}", "Attributes", 0, "DWord");
        foreach (var (group, setting, v) in Tuned(tweak))
        {
            cfg.Run("/setacvalueindex", plan, group, setting, v);
            cfg.Run("/setdcvalueindex", plan, group, setting, v);
        }
        foreach (var x in Overridden(tweak))
            cfg.Run("/requestsoverride", "PROCESS", x, "DISPLAY", "SYSTEM", "AWAYMODE");
        cfg.Run("/setactive", plan);
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        var cfg = Power.Cfg(c);
        foreach (var x in Overridden(tweak))
            cfg.Run("/requestsoverride", "PROCESS", x);
        foreach (var k in HiddenSettings(tweak))
            c.Registry.SetValue($@"HKLM:\SYSTEM\ControlSet001\Control\Power\PowerSettings\{k}", "Attributes", 1, "DWord");
        new PowerPlanService(cfg).RemoveAkariPlan();
    }
}
