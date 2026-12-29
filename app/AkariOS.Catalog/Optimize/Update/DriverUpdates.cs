using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>
/// src/Tweaks/Optimize/Update/DriverUpdates.ps1 (Files/UpdateSettings.ps1): no drivers from Windows Update. The
/// Home-safe Device Metadata and DriverSearching values plus the Pro policy rows.
/// </summary>
[TweakCode("update-no-driver-updates")]
public sealed class DriverUpdates : ITweakCode
{
    private static RegistryRow Row(string path, string name, object? value, object? def) =>
        new(path, name, "DWord", value, OsValue.Both(def), false);

    public static IReadOnlyList<RegistryRow> Rows { get; } =
    [
        Row(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork", 1, 0),
        Row(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0, 1),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings", "DisableSendGenericDriverNotFoundToWER", 1, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings", "DisableSendRequestAdditionalSoftwareToWER", 1, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DriverSearching", "SearchOrderConfig", 0, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "SetAllowOptionalContent", 0, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "AllowTemporaryEnterpriseFeatureControl", 0, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "IncludeRecommendedUpdates", 0, null),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "EnableFeaturedSoftware", 0, null),
    ];

    public TweakState Detect(Tweak tweak, TweakContext c) => c.Registry.State(Rows, c.System.Build);

    public void Apply(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Rows, TweakMode.Apply, c.System.Build);

    public void Revert(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Rows, TweakMode.Revert, c.System.Build);
}
