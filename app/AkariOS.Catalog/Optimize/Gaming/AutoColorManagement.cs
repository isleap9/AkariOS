using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Gaming;

/// <summary>
/// src/Tweaks/Optimize/Gaming/AutoColorManagement.ps1 (from the native app): AutoColorManagementEnabled = 1 in every display's
/// MonitorDataStore subkey; Revert removes it (Windows decides). Unknown when Windows keeps no display data.
/// </summary>
[TweakCode("gaming-auto-color-management")]
public sealed class AutoColorManagement : ITweakCode
{
    public const string Store = @"HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MonitorDataStore";
    private const string Name = "AutoColorManagementEnabled";

    private static IEnumerable<string> Displays(TweakContext c) => c.Registry.SubKeys(Store).Select(d => $@"{Store}\{d}");

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var values = Displays(c).Select(d => c.Registry.GetValue(d, Name)).ToList();
        if (values.Count == 0) return TweakState.Unknown;
        if (values.All(v => v is uint u && u == 1)) return TweakState.Optimized;
        return values.All(v => v is null) ? TweakState.Default : TweakState.Custom;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var d in Displays(c)) c.Registry.SetValue(d, Name, 1, "DWord");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var d in Displays(c)) c.Registry.RemoveValue(d, Name);
    }
}
