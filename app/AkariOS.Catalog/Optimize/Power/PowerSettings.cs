using System.Globalization;
using AkariOS.Core.Data;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Power;

/// <summary>One power setting of the active plan: its subgroup and setting GUIDs (powercfg's own).</summary>
public sealed record PowerSetting(string Subgroup, string Setting);

/// <summary>
/// The power settings from the native app (N8 of app/PLAN-akari-tool.md, src/Tweaks/Optimize/Power): each a Choice whose value
/// goes to the active plan, plugged in (AC) and on battery (DC) alike. Read through powercfg /qh (the last two indexes it
/// prints, as <see cref="SignInAfterSleep"/>); written with /setacvalueindex, /setdcvalueindex, then /setactive so it
/// takes effect. "Default" = the active plan's own defaults, AC and DC apart, read from where Windows keeps them:
/// Power\User\Default\PowerSchemes\&lt;plan&gt;\&lt;subgroup&gt;\&lt;setting&gt;, else the setting's
/// DefaultPowerSchemeValues\&lt;plan&gt;; a plan Windows has no defaults for (a copied one, such as AkariOS's Ultimate
/// Performance plan) takes Balanced's.
/// </summary>
public static class PowerSettings
{
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string PowerKey = @"HKLM:\SYSTEM\CurrentControlSet\Control\Power";
    public const string DefaultValue = "Default";

    private const string Video = "7516b95f-f776-4464-8c53-06167f40cc99";
    private const string Sleep = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
    private const string Disk = "0012ee47-9041-4b5d-9b77-535fba8b1442";
    private const string Usb = "2a737441-1930-4402-8d77-b2bebba308a3";
    private const string Pcie = "501a4d13-42af-4429-9fd1-a8218c268e20";
    private const string Processor = "54533251-82be-4824-96c1-47b60b740d00";
    private const string Buttons = "4f971e89-eebd-4455-a8de-9e59040e7347";
    private const string Battery = "e73a048d-bf27-4f12-9731-8b2076e8891f";

    /// <summary>Tweak id → its setting.</summary>
    public static IReadOnlyDictionary<string, PowerSetting> Table { get; } = new Dictionary<string, PowerSetting>(StringComparer.Ordinal)
    {
        ["power-display-timeout"] = new(Video, "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"),
        ["power-sleep-timeout"] = new(Sleep, "29f6c1db-86da-48c5-9fdb-f2b67b1f44da"),
        ["power-hibernate-timeout"] = new(Sleep, "9d7815a6-7ee4-497e-8888-515a05f02364"),
        ["power-hybrid-sleep"] = new(Sleep, "94ac6d29-73ce-41a6-809f-6363ba21b47e"),
        ["power-wake-timers"] = new(Sleep, "bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d"),
        ["power-disk-timeout"] = new(Disk, "6738e2c4-e8a5-4a42-b16a-e040e769756e"),
        ["power-usb-selective-suspend"] = new(Usb, "48e6b7a6-50f5-4782-a5d4-53bb8f07e226"),
        ["power-pcie-link-state"] = new(Pcie, "ee12f906-d277-404b-b6da-e5fa1a576df5"),
        ["power-processor-min"] = new(Processor, "893dee8e-2bef-41e0-89c6-b55d0929964c"),
        ["power-processor-max"] = new(Processor, "bc5038f7-23e0-4960-96da-33abaf5935ec"),
        ["power-boost-mode"] = new(Processor, "be337238-0d82-4146-a960-4f3749d470c7"),
        ["power-processor-epp"] = new(Processor, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863"),
        ["power-increase-policy"] = new(Processor, "465e1f50-b610-473a-ab58-00d1077dc418"),
        ["power-decrease-policy"] = new(Processor, "40fbefc7-2e9d-4d25-a185-0cfd8574bac6"),
        ["power-increase-threshold"] = new(Processor, "06cadf0e-64ed-448a-8927-ce7bf90eb35d"),
        ["power-decrease-threshold"] = new(Processor, "12a0ab44-fe28-4fa9-b3bd-4b64f44960a6"),
        ["power-button-action"] = new(Buttons, "7648efa3-dd9c-4e3e-b566-50f929386280"),
        ["power-sleep-button-action"] = new(Buttons, "96996bc0-ad50-47ec-923b-6f41874dd9eb"),
        ["power-lid-action"] = new(Buttons, "5ca83367-6e45-459f-a27b-476b1d01c936"),
        ["power-low-battery-level"] = new(Battery, "8183ba9a-e910-48da-8769-14ae6dc1170a"),
        ["power-low-battery-action"] = new(Battery, "d8742dcb-3e6a-4b3c-b3fe-374623cdcf06"),
        ["power-low-battery-notification"] = new(Battery, "bcded951-187b-4d05-bccc-f7e51960c258"),
        ["power-critical-battery-level"] = new(Battery, "9a66d8d7-4ff7-4ef9-b5a2-5a326ca2a469"),
        ["power-critical-battery-action"] = new(Battery, "637ea02f-bbcb-4015-8e2c-a1c7b9c0b546"),
        ["power-critical-battery-notification"] = new(Battery, "5dbb7c9f-38e9-40d2-9749-4f8a0e9f640f"),
        ["power-reserve-battery-level"] = new(Battery, "f3c5027d-cd16-4930-aa6b-90db844a8f00"),
        ["power-javascript-timer"] = new("02f815b5-a5cf-4c84-bf20-649d1f75d3d8", "4c793e7d-a264-42e1-87d3-7a0d2f523ccd"),
        ["power-desktop-slideshow"] = new("0d7dbae2-4294-402a-ba8e-26777e8488cd", "309dce9b-bef4-4119-9921-a851fb12f0f4"),
        ["power-wireless-mode"] = new("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a"),
        ["power-usb-hub-timeout"] = new("2a737441-1930-4402-8d77-b2bebba308a3", "0853a681-27c8-4100-a2fd-82013e970683"),
        ["power-usb3-link-pm"] = new("2a737441-1930-4402-8d77-b2bebba308a3", "d4e98f31-5ffe-4ce1-be31-1b38b384c009"),
        ["power-intel-graphics"] = new("44f3beca-a7c0-460e-9df2-bb8b99e0cba6", "3619c3f2-afb2-4afc-b0e9-e7fef372de36"),
        ["power-cooling-policy"] = new("54533251-82be-4824-96c1-47b60b740d00", "94d3a615-a899-4ac5-ae2b-e4d8f634367f"),
        ["power-core-parking-min"] = new("54533251-82be-4824-96c1-47b60b740d00", "0cc5b647-c1df-4637-891a-dec35c318583"),
        ["power-core-parking-max"] = new("54533251-82be-4824-96c1-47b60b740d00", "ea062031-0e34-4ff1-9b6d-eb1059334028"),
        ["power-sharing-media"] = new("9596fb26-9850-41fd-ac3e-f7c3c00afd4b", "03680956-93bc-4294-bba6-4e0f09bb717f"),
        ["power-video-quality-bias"] = new("9596fb26-9850-41fd-ac3e-f7c3c00afd4b", "10778347-1370-4ee0-8bbd-33bdacaade49"),
        ["power-video-playback"] = new("9596fb26-9850-41fd-ac3e-f7c3c00afd4b", "34c7b99f-9a6d-4b3c-8dc7-b6693b78cef4"),
        ["power-energy-saver-level"] = new("de830923-a562-41af-a086-e3a2c6bad2da", "e69653ca-cf7f-4f05-aa73-cb833fa90ad4"),
        ["power-energy-saver-brightness"] = new("de830923-a562-41af-a086-e3a2c6bad2da", "13d09884-f74e-474a-a852-b6bde8ad03a8"),
        ["power-energy-saver-policy"] = new("de830923-a562-41af-a086-e3a2c6bad2da", "5c5bb349-ad29-4ee2-9d0b-2b25270f7a81"),
        ["power-amd-slider"] = new("c763b4ec-0e50-4b6b-9bed-2b92a6ee884e", "7ec1751b-60ed-4588-afb5-9819d3d77d90"),
        ["power-ati-powerplay"] = new("f693fb01-e858-4f00-b20f-f30e12ac06d6", "191f65b5-d45c-4a4f-8aae-1ab8bfd980e6"),
        ["power-switchable-graphics"] = new("e276e160-7cb0-43c6-b20b-73f5dce39954", "a1662ab2-9d34-4e53-ba8b-2639b9e20857"),
    };

    public static PowerSetting Of(Tweak t) =>
        Table.TryGetValue(t.Id, out var s) ? s : throw new KeyNotFoundException($"{t.Id} is not a power setting");

    /// <summary>The active plan's AC and DC indexes; throws when powercfg doesn't print both (an unknown setting).</summary>
    public static (int Ac, int Dc) Read(TweakContext c, PowerSetting s)
    {
        var v = SignInAfterSleep.Indexes(Power.Cfg(c).Run("/qh", "scheme_current", s.Subgroup, s.Setting));
        if (v.Count < 2) throw new InvalidOperationException($"powercfg does not know the power setting {s.Setting}");
        return (v[0], v[1]);
    }

    public static void Write(TweakContext c, PowerSetting s, int ac, int dc)
    {
        var cfg = Power.Cfg(c);
        cfg.Run("/setacvalueindex", "scheme_current", s.Subgroup, s.Setting, ac.ToString(CultureInfo.InvariantCulture));
        cfg.Run("/setdcvalueindex", "scheme_current", s.Subgroup, s.Setting, dc.ToString(CultureInfo.InvariantCulture));
        cfg.Run("/setactive", "scheme_current");
    }

    /// <summary>The active plan (Power\User\PowerSchemes' ActivePowerScheme), Balanced when Windows names none.</summary>
    public static string ActivePlan(TweakContext c) =>
        DataValues.Text(c.Registry.GetValue($@"{PowerKey}\User\PowerSchemes", "ActivePowerScheme")) is { Length: > 0 } p ? p : Balanced;

    /// <summary>The plan's own defaults for the setting, AC and DC; throws when Windows keeps none.</summary>
    public static (int Ac, int Dc) Defaults(TweakContext c, PowerSetting s)
    {
        var plan = ActivePlan(c);
        foreach (var key in new[]
        {
            $@"{PowerKey}\User\Default\PowerSchemes\{plan}\{s.Subgroup}\{s.Setting}",
            $@"{PowerKey}\PowerSettings\{s.Subgroup}\{s.Setting}\DefaultPowerSchemeValues\{plan}",
            $@"{PowerKey}\PowerSettings\{s.Subgroup}\{s.Setting}\DefaultPowerSchemeValues\{Balanced}",
        })
        {
            if (Index(c.Registry.GetValue(key, "ACSettingIndex")) is int ac && Index(c.Registry.GetValue(key, "DCSettingIndex")) is int dc) return (ac, dc);
        }
        throw new InvalidOperationException($"Windows keeps no default for the power setting {s.Setting}");
    }

    private static int? Index(object? v) => v switch
    {
        int i => i,
        uint u => unchecked((int)u),
        long l => unchecked((int)l),
        _ => null,
    };
}

/// <summary>
/// A power setting's Choice (src/Tweaks/Optimize/Power, its Value / Apply / Revert blocks): the value when AC and DC hold
/// the same one of its Choices, "Default" when they hold the plan's defaults, else none of its values (Custom). Apply
/// writes the picked value to both ("Default" = the plan's defaults), Revert the plan's defaults.
/// </summary>
public abstract class PowerSettingChoice : ITweakCode
{
    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var s = PowerSettings.Of(tweak);
        var (ac, dc) = PowerSettings.Read(c, s);
        var text = ac.ToString(CultureInfo.InvariantCulture);
        if (ac == dc && tweak.Choices.Any(ch => DataValues.Text(ch.Value) == text)) return text;
        return PowerSettings.Defaults(c, s) == (ac, dc) ? PowerSettings.DefaultValue : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var s = PowerSettings.Of(tweak);
        var text = DataValues.Text(value);
        if (text == PowerSettings.DefaultValue) { Reset(c, s); return; }
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) throw new ArgumentException($"unknown value {value}");
        PowerSettings.Write(c, s, v, v);
    }

    public void Revert(Tweak tweak, TweakContext c, object? value) => Reset(c, PowerSettings.Of(tweak));

    private static void Reset(TweakContext c, PowerSetting s)
    {
        var (ac, dc) = PowerSettings.Defaults(c, s);
        PowerSettings.Write(c, s, ac, dc);
    }
}

[TweakCode("power-display-timeout")] public sealed class DisplayTimeout : PowerSettingChoice;
[TweakCode("power-sleep-timeout")] public sealed class SleepTimeout : PowerSettingChoice;
[TweakCode("power-hibernate-timeout")] public sealed class HibernateTimeout : PowerSettingChoice;
[TweakCode("power-hybrid-sleep")] public sealed class HybridSleep : PowerSettingChoice;
[TweakCode("power-wake-timers")] public sealed class WakeTimers : PowerSettingChoice;
[TweakCode("power-disk-timeout")] public sealed class DiskTimeout : PowerSettingChoice;
[TweakCode("power-usb-selective-suspend")] public sealed class UsbSelectiveSuspend : PowerSettingChoice;
[TweakCode("power-pcie-link-state")] public sealed class PcieLinkState : PowerSettingChoice;
[TweakCode("power-processor-min")] public sealed class ProcessorMin : PowerSettingChoice;
[TweakCode("power-processor-max")] public sealed class ProcessorMax : PowerSettingChoice;
[TweakCode("power-boost-mode")] public sealed class BoostMode : PowerSettingChoice;
[TweakCode("power-processor-epp")] public sealed class ProcessorEpp : PowerSettingChoice;
[TweakCode("power-increase-policy")] public sealed class IncreasePolicy : PowerSettingChoice;
[TweakCode("power-decrease-policy")] public sealed class DecreasePolicy : PowerSettingChoice;
[TweakCode("power-increase-threshold")] public sealed class IncreaseThreshold : PowerSettingChoice;
[TweakCode("power-decrease-threshold")] public sealed class DecreaseThreshold : PowerSettingChoice;
[TweakCode("power-button-action")] public sealed class PowerButtonAction : PowerSettingChoice;
[TweakCode("power-sleep-button-action")] public sealed class SleepButtonAction : PowerSettingChoice;
[TweakCode("power-lid-action")] public sealed class LidAction : PowerSettingChoice;
[TweakCode("power-low-battery-level")] public sealed class LowBatteryLevel : PowerSettingChoice;
[TweakCode("power-low-battery-action")] public sealed class LowBatteryAction : PowerSettingChoice;
[TweakCode("power-low-battery-notification")] public sealed class LowBatteryNotification : PowerSettingChoice;
[TweakCode("power-critical-battery-level")] public sealed class CriticalBatteryLevel : PowerSettingChoice;
[TweakCode("power-critical-battery-action")] public sealed class CriticalBatteryAction : PowerSettingChoice;
[TweakCode("power-critical-battery-notification")] public sealed class CriticalBatteryNotification : PowerSettingChoice;
[TweakCode("power-reserve-battery-level")] public sealed class ReserveBatteryLevel : PowerSettingChoice;
[TweakCode("power-javascript-timer")] public sealed class JavascriptTimer : PowerSettingChoice;
[TweakCode("power-desktop-slideshow")] public sealed class DesktopSlideshow : PowerSettingChoice;
[TweakCode("power-wireless-mode")] public sealed class WirelessPowerMode : PowerSettingChoice;
[TweakCode("power-usb-hub-timeout")] public sealed class UsbHubTimeout : PowerSettingChoice;
[TweakCode("power-usb3-link-pm")] public sealed class Usb3LinkPm : PowerSettingChoice;
[TweakCode("power-intel-graphics")] public sealed class IntelGraphicsPowerPlan : PowerSettingChoice;
[TweakCode("power-cooling-policy")] public sealed class SystemCoolingPolicy : PowerSettingChoice;
[TweakCode("power-core-parking-min")] public sealed class CoreParkingMin : PowerSettingChoice;
[TweakCode("power-core-parking-max")] public sealed class CoreParkingMax : PowerSettingChoice;
[TweakCode("power-sharing-media")] public sealed class SharingMedia : PowerSettingChoice;
[TweakCode("power-video-quality-bias")] public sealed class VideoQualityBias : PowerSettingChoice;
[TweakCode("power-video-playback")] public sealed class VideoPlayback : PowerSettingChoice;
[TweakCode("power-energy-saver-level")] public sealed class EnergySaverLevel : PowerSettingChoice;
[TweakCode("power-energy-saver-brightness")] public sealed class EnergySaverBrightness : PowerSettingChoice;
[TweakCode("power-energy-saver-policy")] public sealed class EnergySaverPolicy : PowerSettingChoice;
[TweakCode("power-amd-slider")] public sealed class AmdPowerSlider : PowerSettingChoice;
[TweakCode("power-ati-powerplay")] public sealed class AtiPowerPlay : PowerSettingChoice;
[TweakCode("power-switchable-graphics")] public sealed class SwitchableGraphics : PowerSettingChoice;
