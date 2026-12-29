using AkariOS.Core.Data;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Explorer;

/// <summary>src/Tweaks/Customize/Explorer/ClassicContextMenu.ps1 and its Files/ClassicMenu.ps1: the file's two rows
/// (the {86ca1aa0-...} override), and on builds that can have Windows 11's redesigned menu (KB5127936: 26100 and later
/// from update revision 9818, 28000 and later) the same empty InprocServer32 for its {51668040-...} handler: After
/// writes it on Apply and deletes it on Revert (every build), Detect reads both where the new one can exist.</summary>
[TweakCode("explorer-classic-context-menu")]
public sealed class ClassicContextMenu : ITweakCode
{
    private const string Nt = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
    private const string NewMenu = @"HKCU:\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}";

    /// <summary>Test-ClassicMenuNew: a build and update revision that can have the new menu. Pure.</summary>
    public static bool CanHaveNewMenu(int build, int revision) => build >= 28000 || (build >= 26100 && revision >= 9818);

    public static IReadOnlyList<RegistryRow> NewMenuRows() =>
    [
        FileData.Row($@"{NewMenu}\InprocServer32", "(default)", "String", "", null),
        FileData.KeyRow(NewMenu),
    ];

    private static bool NewMenuHere(TweakContext c)
    {
        var ubr = DataValues.Text(c.Registry.GetValue(Nt, "UBR"));
        return CanHaveNewMenu(c.System.Build, int.TryParse(ubr, out var u) ? u : 0);
    }

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var rows = (tweak.Registry ?? []).ToList();
        if (NewMenuHere(c)) rows.AddRange(NewMenuRows());
        return c.Registry.State(rows, c.System.Build);
    }

    public void After(Tweak tweak, TweakContext c, TweakMode mode)
    {
        if (mode == TweakMode.Revert) c.Registry.Invoke(NewMenuRows(), TweakMode.Revert, c.System.Build);
        else if (NewMenuHere(c)) c.Registry.Invoke(NewMenuRows(), TweakMode.Apply, c.System.Build);
    }
}
