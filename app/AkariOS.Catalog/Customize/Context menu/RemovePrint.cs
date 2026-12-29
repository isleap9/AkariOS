using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.ContextMenu;

/// <summary>
/// context-remove-print: ProgrammaticAccessOnly on each print verb this Windows has (the verbs were compiled from the
/// old PrintVerbs.ps1 list). Unknown when Windows has none of them.
/// </summary>
[TweakCode("context-remove-print")]
public sealed class RemovePrint : ITweakCode
{
    private const string Classes = @"HKLM:\SOFTWARE\Classes";

    private static readonly string[] VerbSubkeys =
    [
        @"AppX4ztfk9wxr86nxmzzq47px0nh0e58b8fw\Shell\Print", @"SystemFileAssociations\image\shell\print", @"batfile\shell\print",
        @"cmdfile\shell\print", @"docxfile\shell\print", @"fonfile\shell\print", @"htmlfile\shell\print", @"inffile\shell\print",
        @"inifile\shell\print", @"JSEFile\Shell\Print", @"otffile\shell\print", @"pfmfile\shell\print", @"regfile\shell\print",
        @"rtffile\shell\print", @"ttcfile\shell\print", @"ttffile\shell\print", @"txtfile\shell\print", @"VBEFile\Shell\Print",
        @"VBSFile\Shell\Print", @"WSFFile\Shell\Print",
    ];

    public static IReadOnlyList<RegistryRow> Verbs(Tweak t, TweakContext c) =>
        [.. VerbSubkeys.Select(v => $@"{Classes}\{v}").Where(c.Registry.KeyExists)
            .Select(path => new RegistryRow(path, "ProgrammaticAccessOnly", "String", "", OsValue.Both(null), false))];

    public TweakState Detect(Tweak tweak, TweakContext c) =>
        Verbs(tweak, c) is { Count: > 0 } rows ? c.Registry.State(rows, c.System.Build) : TweakState.Unknown;

    public void Apply(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Verbs(tweak, c), TweakMode.Apply, c.System.Build);

    public void Revert(Tweak tweak, TweakContext c, object? value) => c.Registry.Invoke(Verbs(tweak, c), TweakMode.Revert, c.System.Build);
}
