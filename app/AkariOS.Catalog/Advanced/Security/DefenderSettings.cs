using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Advanced.Security;

/// <summary>src/Tweaks/Advanced/Security/DefenderSettings.ps1: the Windows Security values of Files/defender-settings.psd1
/// (including SmartScreen for Edge and Store apps), written in Safe Mode as TrustedInstaller and then as admin (the HKCU
/// rows the real user's). Prepare (normal mode) turns Defender's scheduled tasks off or back on: Safe Mode has no Task
/// Scheduler. Apply also clears virtualization-based security (its registry value and three bcdedit settings, which have
/// no Revert: Windows turns them back on with memory integrity).</summary>
[TweakCode("security-defender-settings")]
public sealed class DefenderSettings : ITweakCode
{
    public static IReadOnlyList<RegistryRow> Rows(Tweak tweak, TweakContext c) => DefenderRows.Read(tweak, c, "defender-settings.psd1");

    // Windows bumps the firewall's notification Epoch value itself: not part of the State check
    private static bool IsEpoch(RegistryRow r) =>
        string.Equals(r.Name, "Epoch", StringComparison.OrdinalIgnoreCase)
        && string.Equals(r.Path, @"HKLM:\SYSTEM\CurrentControlSet\Services\SharedAccess\Epoch", StringComparison.OrdinalIgnoreCase);

    public TweakState Detect(Tweak tweak, TweakContext c) =>
        c.Registry.State(Rows(tweak, c).Where(r => !IsEpoch(r)), c.System.Build);

    public void Prepare(Tweak tweak, TweakContext c, TweakMode mode) => DefenderTasks.SetEnabled(c, mode);

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        Write(tweak, c, TweakMode.Apply);
        c.Registry.RemoveValue(@"HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity");
        var bcd = TweakServices.Need(c.Services.BcdEdit, "bcdedit");
        foreach (var v in new[] { "allowedinmemorysettings", "isolatedcontext", "hypervisorlaunchtype" }) bcd.Run($"/deletevalue {v}");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value) => Write(tweak, c, TweakMode.Revert);

    private static void Write(Tweak tweak, TweakContext c, TweakMode mode)
    {
        var rows = Rows(tweak, c);
        DefenderRows.Write(c, rows, rows, mode, r => r.Name ?? r.Path);
    }
}