using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Explorer;

/// <summary>src/Tweaks/Customize/Explorer/DownloadsNoGrouping.ps1 (Sophia's FolderGroupBy): the file's rows, then on
/// Apply the views Explorer already saved for the Downloads folder type (each Bags\&lt;n&gt;\Shell\{885A186E-...}) deleted,
/// so Downloads opens ungrouped at once. Revert: the rows only.</summary>
[TweakCode("explorer-downloads-no-grouping")]
public sealed class DownloadsNoGrouping : ITweakCode
{
    public const string Bags = @"HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags";
    public const string View = @"Shell\{885A186E-A440-4ADA-812B-DB871B942259}";

    public void After(Tweak tweak, TweakContext c, TweakMode mode)
    {
        if (mode != TweakMode.Apply) return;
        foreach (var bag in c.Registry.SubKeys(Bags))
        {
            var view = $@"{Bags}\{bag}\{View}";
            if (c.Registry.KeyExists(view)) c.Registry.DeleteKey(view);
        }
    }
}
