using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>
/// src/Tweaks/Optimize/Update/DeliveryOptimization.ps1 (Files/UpdateSettings.ps1): Delivery Optimization in one
/// Choice. The Windows Update service account's own DownloadMode (Home-safe) and the DODownloadMode policy (Pro
/// locks it); Default removes both.
/// </summary>
[TweakCode("update-delivery-optimization")]
public sealed class DeliveryOptimization : ITweakCode
{
    private const string Service = @"Registry::HKEY_USERS\S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings";
    private const string Policy = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
    private static readonly string[] Modes = ["Default", "LanOnly", "LanAndInternet", "Disabled"];

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var svc = c.Registry.GetValue(Service, "DownloadMode");
        var pol = c.Registry.GetValue(Policy, "DODownloadMode");
        if (svc is null && pol is null) return "Default";
        if (svc is not null && pol is not null && RegistryEngine.Matches(svc, pol))
        {
            if (RegistryEngine.Matches(svc, 1)) return "LanOnly";
            if (RegistryEngine.Matches(svc, 3)) return "LanAndInternet";
            if (RegistryEngine.Matches(svc, 99)) return "Disabled";
        }
        return null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => Set(c, DataValues.Text(value) ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => Set(c, "Default");

    private static void Set(TweakContext c, string mode)
    {
        if (!Modes.Contains(mode, StringComparer.Ordinal)) throw new InvalidOperationException($"unknown value {mode}");
        if (mode == "Default")
        {
            c.Registry.RemoveValue(Service, "DownloadMode");
            c.Registry.RemoveValue(Policy, "DODownloadMode");
            return;
        }
        var v = mode switch
        {
            "LanOnly" => 1,
            "LanAndInternet" => 3,
            "Disabled" => 99,
            _ => throw new InvalidOperationException($"unknown value {mode}"),
        };
        c.Registry.SetValue(Service, "DownloadMode", v, "DWord");
        c.Registry.SetValue(Policy, "DODownloadMode", v, "DWord");
    }
}
