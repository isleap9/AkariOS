using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's SharedAccess service setting (breaks Mobile hotspot).</summary>
[TweakCode("lite-sharedaccess")]
public sealed class LiteSharedAccess : ITweakCode
{
    public static readonly IReadOnlyList<(string Name, int Start)> Services = [("SharedAccess", 4)];

    public void Apply(Tweak tweak, TweakContext c, object? value) => LiteServices.Set(c, Services);
}
