using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.ContextMenu;

/// <summary>A Tweak whose rows are written as TrustedInstaller: its compiled rows from CatalogData.</summary>
public static class TrustedRows
{
    public static IReadOnlyList<RegistryRow> Of(Tweak t, string block) => CatalogData.TrustedRows(t.Id, block);

    public static TweakState Detect(Tweak t, TweakContext c) => c.Registry.State(Of(t, "Detect"), c.System.Build);

    public static void Change(Tweak t, TweakContext c, TweakMode mode) =>
        c.Registry.Invoke(Of(t, mode.ToString()), mode, c.System.Build, asTrusted: true);
}
