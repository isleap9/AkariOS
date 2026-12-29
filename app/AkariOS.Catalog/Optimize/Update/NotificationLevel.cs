using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>
/// src/Tweaks/Optimize/Update/NotificationLevel.ps1 (Files/UpdateSettings.ps1): update notifications in one Choice
/// over the Windows Update group policies. All removes the policies; None hides restart warnings too.
/// </summary>
[TweakCode("update-notification-level")]
public sealed class NotificationLevel : ITweakCode
{
    private const string Policy = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    private const string HkcuPolicy = @"HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    private static readonly string[] Modes = ["All", "NoNotifications", "None"];
    private static readonly string[] PolicyNames = ["SetUpdateNotificationLevel", "UpdateNotificationLevel", "NoUpdateNotificationsDuringActiveHours"];

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var set = c.Registry.GetValue(Policy, "SetUpdateNotificationLevel");
        var level = c.Registry.GetValue(Policy, "UpdateNotificationLevel");
        if (set is null && level is null) return "All";
        if (RegistryEngine.Matches(set, 1) && RegistryEngine.Matches(level, 1)) return "NoNotifications";
        if (RegistryEngine.Matches(set, 1) && RegistryEngine.Matches(level, 2)) return "None";
        return null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => Set(c, DataValues.Text(value) ?? "All");

    public void Revert(Tweak tweak, TweakContext c, object? value) => Set(c, "All");

    private static void Set(TweakContext c, string mode)
    {
        if (!Modes.Contains(mode, StringComparer.Ordinal)) throw new InvalidOperationException($"unknown value {mode}");
        c.Registry.RemoveValue(HkcuPolicy, "SetUpdateNotificationLevel");
        if (mode == "All")
        {
            foreach (var name in PolicyNames) c.Registry.RemoveValue(Policy, name);
            return;
        }
        c.Registry.SetValue(Policy, "SetUpdateNotificationLevel", 1, "DWord");
        c.Registry.SetValue(Policy, "UpdateNotificationLevel", mode == "None" ? 2 : 1, "DWord");
        c.Registry.SetValue(Policy, "NoUpdateNotificationsDuringActiveHours", 0, "DWord");
    }
}
