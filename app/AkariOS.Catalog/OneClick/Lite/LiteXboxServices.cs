using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Remove-Xbox services (Set-Svc $s disabled).</summary>
[TweakCode("lite-xbox-services")]
public sealed class LiteXboxServices : ITweakCode
{
    public static readonly IReadOnlyList<(string Name, int Start)> Services =
    [
        ("XblAuthManager", 4),
        ("XblGameSave", 4),
        ("XboxNetApiSvc", 4),
    ];

    public void Apply(Tweak tweak, TweakContext c, object? value) => LiteServices.Set(c, Services);
}
