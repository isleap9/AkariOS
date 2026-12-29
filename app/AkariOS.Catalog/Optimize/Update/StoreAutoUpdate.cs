using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>
/// src/Tweaks/Optimize/Update/StoreAutoUpdate.ps1 (Files/UpdateSettings.ps1): the Store's own AutoDownload setting
/// plus the policy, in one Toggle. Default removes both.
/// </summary>
[TweakCode("update-store-auto-update")]
public sealed class StoreAutoUpdate : ITweakCode
{
    private static RegistryRow Row(string path) => new(path, "AutoDownload", "DWord", 2, OsValue.Both(null), false);

    public static IReadOnlyList<RegistryRow> Rows { get; } =
    [
        Row(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate"),
        Row(@"HKLM:\SOFTWARE\Policies\Microsoft\WindowsStore"),
    ];

    public TweakState Detect(Tweak tweak, TweakContext c) => c.Registry.State(Rows, c.System.Build);

    public void Apply(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Rows, TweakMode.Apply, c.System.Build);

    public void Revert(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Rows, TweakMode.Revert, c.System.Build);
}
