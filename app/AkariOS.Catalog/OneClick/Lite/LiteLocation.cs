using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's location off: its registry rows and the location service.</summary>
[TweakCode("lite-location")]
public sealed class LiteLocation : ITweakCode
{
    public static readonly IReadOnlyList<RegistryRow> Rows =
    [
        new(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "String", "Deny", new OsValue(null, null), false),
        new(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Sensor\Overrides\{BFA794E4-F964-4FDB-90F6-51056BFE4B44}", "SensorPermissionState", "DWord", 0, new OsValue(null, null), false),
        new(@"HKLM:\SYSTEM\Maps", "AutoUpdateEnabled", "DWord", 0, new OsValue(null, null), false),
    ];

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        foreach (var r in Rows)
        {
            try { c.Registry.Invoke([r], TweakMode.Apply, c.System.Build); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                c.Registry.Invoke([r], TweakMode.Apply, c.System.Build, asTrusted: true);
            }
        }
        if (c.Registry.KeyExists($@"{ServiceStart.Root}\lfsvc"))
        {
            try { ServiceStart.Set(c.Registry, "lfsvc", "Disabled"); }
            catch (Exception e) { c.Log.Write($"Warning: service lfsvc: {e.Message}"); }
        }
    }
}
