using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Disk Cleanup launch (cleanmgr /d C: /VERYLOWDISK).</summary>
[TweakCode("lite-disk-cleanup")]
public sealed class LiteDiskCleanup : ITweakCode
{
    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var s = c.Services;
        var windows = TweakServices.Folder(s.Windows, "Windows");
        var drive = TweakServices.Folder(s.SystemDrive, "system drive").TrimEnd('\\');
        TweakServices.Need(s.Exe, "program runner").Run(Path.Combine(windows, "System32", "cleanmgr.exe"), $"/d {drive} /VERYLOWDISK", wait: false);
    }
}
