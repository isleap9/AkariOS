using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Optimize;

/// <summary>Built-in catalog entries converted from the Winhance reference catalog for the sound feature.</summary>
internal static class SoundCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("sound-startup", "Windows startup sound", "Plays the Windows startup sound when the computer boots up.", "System sounds", "sound", section: "optimize", order: 10, preference: true, targets: [new RegTarget("DisableStartupSound", ["HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\Authentication\\LogonUI\\BootAnimation"], "DisableStartupSound", RegistryValueType.DWord), new RegTarget("UserSetting_DisableStartupSound", ["HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\EditionOverrides"], "UserSetting_DisableStartupSound", RegistryValueType.DWord)], states: [St("on", "On", set: [("DisableStartupSound", Of(0).OrAbsent()), ("UserSetting_DisableStartupSound", Of(0).OrAbsent())]),
                St("off", "Off", set: [("DisableStartupSound", Of(1)), ("UserSetting_DisableStartupSound", Of(1).OrAbsent())], roles: [Rec, Def], fallback: true)], glyph: "\uE7F4", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-communication-ducking", "Sound ducking during calls", "Automatically lowers the volume of media and other apps when Windows detects communication activity: mute everything else, lower other sounds by 80% or 50%, or do nothing.", "System sounds", "sound", section: "optimize", order: 20, preference: true, targets: [new RegTarget("UserDuckingPreference", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Multimedia\\Audio"], "UserDuckingPreference", RegistryValueType.DWord)], states: [St("silence-everything-else", "Silence everything else", set: [("UserDuckingPreference", Of(0))]),
                St("lower-other-sounds-by-80", "Lower other sounds by 80%", set: [("UserDuckingPreference", Of(1).OrAbsent())], roles: [Def]),
                St("lower-other-sounds-by-50", "Lower other sounds by 50%", set: [("UserDuckingPreference", Of(2))]),
                St("leave-other-sounds-alone", "Leave other sounds alone", set: [("UserDuckingPreference", Of(3))], roles: [Rec])], glyph: "\uE767", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-narrator-audio-ducking", "Narrator audio ducking", "Allows Narrator to lower the volume of other applications automatically while it speaks.", "System sounds", "sound", section: "optimize", order: 30, targets: [new RegTarget("DuckAudio", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Narrator\\NoRoam"], "DuckAudio", RegistryValueType.DWord)], states: [St("on", "On", set: [("DuckAudio", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("DuckAudio", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE74F", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-voice-activation", "Voice activation for apps", "Allows apps to listen for and respond to voice activation commands while running.", "System sounds", "sound", section: "optimize", order: 40, targets: [new RegTarget("AgentActivationEnabled", ["HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\SpeechOneCore\\Settings"], "AgentActivationEnabled", RegistryValueType.DWord)], states: [St("on", "On", set: [("AgentActivationEnabled", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("AgentActivationEnabled", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE77B", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-voice-activation-last-used", "Voice activation from the lock screen", "Remembers and applies the most recently used voice activation configuration.", "System sounds", "sound", section: "optimize", order: 50, targets: [new RegTarget("AgentActivationLastUsed", ["HKEY_LOCAL_MACHINE\\Software\\Microsoft\\Windows\\CurrentVersion\\SpeechOneCore\\Settings"], "AgentActivationLastUsed", RegistryValueType.DWord)], states: [St("on", "On", set: [("AgentActivationLastUsed", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("AgentActivationLastUsed", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE720", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-accessibility-activation", "Accessibility activation sounds", "Plays sounds when accessibility features such as Sticky Keys or Filter Keys are activated.", "System sounds", "sound", section: "optimize", order: 60, targets: [new RegTarget("Sound on Activation", ["HKEY_CURRENT_USER\\Control Panel\\Accessibility"], "Sound on Activation", RegistryValueType.DWord)], states: [St("on", "On", set: [("Sound on Activation", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Sound on Activation", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE765", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("sound-accessibility-warnings", "Accessibility warning sounds", "Plays warning sounds when attempting to activate accessibility features or when accessibility-related events occur.", "System sounds", "sound", section: "optimize", order: 70, targets: [new RegTarget("Warning Sounds", ["HKEY_CURRENT_USER\\Control Panel\\Accessibility"], "Warning Sounds", RegistryValueType.DWord)], states: [St("on", "On", set: [("Warning Sounds", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Warning Sounds", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE7F4", availability: Availability.Everywhere, apply: ApplyBehavior.None)
    ];
}
