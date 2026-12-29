using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.ContextMenu;

/// <summary>src/Tweaks/Customize/Context menu/Chkdsk.ps1: its Registry rows, which the file builds with code (a helper per submenu item), read out of the
/// file by RowScript.</summary>
[TweakCode("context-chkdsk")]
public sealed class Chkdsk : ITweakCode
{
    public IReadOnlyList<RegistryRow> Rows(Tweak tweak, TweakContext c) => RowScript.Rows(tweak, c);
}
