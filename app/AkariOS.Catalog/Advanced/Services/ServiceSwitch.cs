using System.Globalization;
using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Advanced.Services;

/// <summary>
/// src/Tweaks/Advanced/Services/Files/ServiceSwitch.ps1, what the services-*-off Toggles share: the services of
/// Files/switches.psd1 disabled and stopped, or back at their Windows start types (Files/services.psd1) with the one that
/// brings it back started. advanced-services-off changes the same services, so the State is what the PC has.
/// </summary>
public abstract class ServiceSwitch : ITweakCode
{
    private sealed record Service(string Name, string Start, bool Again);

    private static DataMap Data(Tweak tweak, TweakContext c, string file) =>
        CatalogData.File($"{TweakContext.FolderOf(tweak)}/Files/{file}");

    private static List<Service> Services(Tweak tweak, TweakContext c)
    {
        var s = Data(tweak, c, "switches.psd1").Get(tweak.Id) as DataMap ?? throw new InvalidOperationException($"switches.psd1 has no {tweak.Id}");
        var again = DataValues.AsList(s.Get("Start")).Select(DataValues.Text).ToList();
        var defaults = DataValues.AsList(Data(tweak, c, "services.psd1").Get("Services")).OfType<DataMap>()
            .ToDictionary(r => DataValues.Text(r.Get("Name"))!, r => Convert.ToInt32(r.Get("Default"), CultureInfo.InvariantCulture), StringComparer.OrdinalIgnoreCase);
        return [.. DataValues.AsList(s.Get("Services")).Select(n => DataValues.Text(n)!).Where(n => c.Registry.KeyExists(Key(n)))
            .Select(n => new Service(n, defaults.GetValueOrDefault(n) == 2 ? "Automatic" : "Manual", again.Contains(n)))];
    }

    private static string Key(string name) => $@"{ServiceStart.Root}\{name}";

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var all = Services(tweak, c);
        var off = all.Count(s => RegistryEngine.Matches(c.Registry.GetValue(Key(s.Name), "Start"), 4));
        return off == 0 ? TweakState.Default : off == all.Count ? TweakState.Optimized : TweakState.Custom;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var all = Services(tweak, c);
        foreach (var s in all) ServiceStart.Set(c.Registry, s.Name, "Disabled");
        foreach (var s in all) Control(c, s.Name, "Stop", "stops");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        var all = Services(tweak, c);
        foreach (var s in all) ServiceStart.Set(c.Registry, s.Name, s.Start);
        foreach (var s in all.Where(s => s.Again)) Control(c, s.Name, "Start", "starts");
    }

    private static void Control(TweakContext c, string name, string op, string does)
    {
        try { TweakServices.Need(c.Services.Services, "service manager").Control(name, op); }
        catch (Exception e) { c.Log.Write($"{name} {does} at the next restart ({e.Message})"); }
    }
}

[TweakCode("services-wifi-off")]
public sealed class WifiOff : ServiceSwitch;

[TweakCode("services-bluetooth-off")]
public sealed class BluetoothOff : ServiceSwitch;

[TweakCode("services-vpn-off")]
public sealed class VpnOff : ServiceSwitch;

[TweakCode("services-printing-off")]
public sealed class PrintingOff : ServiceSwitch;
