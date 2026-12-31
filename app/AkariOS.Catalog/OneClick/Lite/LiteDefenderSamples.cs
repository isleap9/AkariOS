using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Defender sample submission off (Set-MpPreference -SubmitSamplesConsent 2).</summary>
[TweakCode("lite-defender-samples")]
public sealed class LiteDefenderSamples : ITweakCode
{
    public const string Key = @"HKLM:\SOFTWARE\Microsoft\Windows Defender\Spynet";

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        RegistryRow row = new(Key, "SubmitSamplesConsent", "DWord", 2, new OsValue(null, null), false);
        try { c.Registry.Invoke([row], TweakMode.Apply, c.System.Build); }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            c.Registry.Invoke([row], TweakMode.Apply, c.System.Build, asTrusted: true);
        }
    }
}
