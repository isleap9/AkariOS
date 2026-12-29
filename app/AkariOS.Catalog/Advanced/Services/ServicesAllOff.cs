using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Advanced.Services;

/// <summary>src/Tweaks/Advanced/Services/ServicesAllOff.ps1: FR33THY's "Services: Off" as its own SafeMode Toggle
/// (the Runner runs it in Safe Mode), through advanced-services-off's helpers (ServicesOff): Optimized while every row
/// is at Off, Default while they are at another known pick, else Custom; Revert = Windows' start types.</summary>
[TweakCode("advanced-services-all-off")]
public sealed class ServicesAllOff : ITweakCode
{
    public TweakState Detect(Tweak tweak, TweakContext c) => ServicesOff.Pick(tweak, c) switch
    {
        "Off" => TweakState.Optimized,
        null => TweakState.Custom,
        _ => TweakState.Default,
    };

    public void Apply(Tweak tweak, TweakContext c, object? value) => ServicesOff.Set(tweak, c, "Off");

    public void Revert(Tweak tweak, TweakContext c, object? value) => ServicesOff.Set(tweak, c, "Default");
}
