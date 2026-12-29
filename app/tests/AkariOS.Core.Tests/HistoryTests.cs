using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

/// <summary>
/// Run history and Undo (X4, src/Core/History.ps1's rules): which Tweaks Undo puts back exactly, a record written by a
/// Run, every value kind put back as it was (missing ones removed), the plan's three lists, the newest 10 kept and an
/// undone record set aside. Rows on a test key, files in a temp folder.
/// </summary>
public sealed class HistoryTests : IDisposable
{
    private readonly TestKey _key = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-history-{Guid.NewGuid():N}");
    private readonly MemorySourceFiles _files = new();
    private readonly MemoryLog _log = new();

    public HistoryTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _key.Dispose();
        Directory.Delete(_dir, true);
    }

    private sealed class CountingExplorer : IExplorer
    {
        public int Restarts { get; private set; }
        public void Restart() => Restarts++;
    }

    private sealed class Code : ITweakCode
    {
        public int Reverts { get; private set; }
        public void Apply(Tweak tweak, TweakContext c, object? value) { }
        public void Revert(Tweak tweak, TweakContext c, object? value) => Reverts++;
    }

    private static string Lists(UndoPlan p) => $"{string.Join(",", p.Exact)}|{string.Join(",", p.Default)}|{string.Join(",", p.Never)}";

    private const string K = @"HKCU:\Software\Akari\Undo";

    [Fact]
    public void A_run_is_recorded_and_undone_value_for_value()
    {
        var code = new Code();
        var loaded = FixtureTweaks.Load(
        [
            FixtureTweaks.Create("undo-tog", name: "undo-tog name", explorer: true,
                registry:
                [
                    FixtureTweaks.ValueRow(K, "Dw", "DWord", 0, 1),
                    FixtureTweaks.ValueRow(K, "Str", "String", "on", null),
                    FixtureTweaks.ValueRow(K, "Exp", "ExpandString", @"%TEMP%\on", null),
                    FixtureTweaks.ValueRow(K, "Bin", "Binary", "01,02", null),
                    FixtureTweaks.ValueRow(K, "Multi", "MultiString", new[] { "x" }, null),
                    FixtureTweaks.ValueRow($@"{K}\Sub", "Missing", "DWord", 1, null),
                ]),
            FixtureTweaks.Create("undo-code", name: "undo-code name", blocks: ["Apply", "Revert"], code: code),
            FixtureTweaks.Create("undo-act", name: "undo-act name", kind: TweakKind.Action, blocks: ["Apply"], code: new Code()),
        ]);
        Assert.Equal("", string.Join(" / ", loaded.Problems.Where(p => p.Level == "Error").Select(p => $"{p.File}: {p.Message}")));
        Tweak? Find(string id) => loaded.Tweaks.FirstOrDefault(t => t.Id == id);
        Assert.True(RunHistory.Undoable(Find("undo-tog")!));
        Assert.False(RunHistory.Undoable(Find("undo-code")!));
        Assert.False(RunHistory.Undoable(Find("undo-act")!));

        var reg = new RegistryEngine(_key.Paths);
        reg.SetValue(K, "Dw", 4000000000u, "DWord");
        reg.SetValue(K, "Str", "mine", "String");
        reg.SetValue(K, "Exp", @"%USERPROFILE%\mine", "ExpandString");
        reg.SetValue(K, "Bin", new byte[] { 255, 0 }, "Binary");
        reg.SetValue(K, "Multi", new[] { "a", "b" }, "MultiString");
        var ctx = new TweakContext(reg, new FakeSystem(), _files, _log);
        var remembered = new JsonRememberedState(Path.Combine(_dir, "state.json"));
        var expected = new ExpectedStore(Path.Combine(_dir, "expected.json"));
        var explorer = new CountingExplorer();
        var runner = new Runner(ctx, new States(ctx, remembered), remembered, explorer, expected: expected);
        var history = new RunHistory(Path.Combine(_dir, "history"), reg, _log);

        PlanItem[] plan = [new("undo-tog", TweakMode.Apply), new("undo-code", TweakMode.Apply), new("undo-act", TweakMode.Apply)];
        var outs = history.Record("Guided run", new DateTime(2026, 11, 26, 10, 0, 0), plan, Find, () => runner.Run(plan, Find));
        Assert.All(outs, o => Assert.Equal(OutcomeKind.Applied, o.Kind));
        Assert.Equal("on", reg.GetValue(K, "Str"));
        Assert.True(expected.All().ContainsKey("undo-tog"));

        var r = history.Last()!;
        Assert.Equal("Guided run", r.Name);
        Assert.Equal(["undo-tog"], r.Before.Keys);
        Assert.Equal(["undo-tog:Applied", "undo-code:Applied", "undo-act:Applied"], r.Outcomes.Select(o => $"{o.Id}:{o.Kind}"));
        var p = RunHistory.Plan(r, Find);
        Assert.Equal("undo-tog|undo-code|undo-act", Lists(p));
        Assert.Contains("- 1 setting go back to what it was before the Run", RunHistory.UndoText(r, p, Find));
        Assert.Contains("- 1 go back to Windows' default (they run code, so their earlier values weren't saved): undo-code name", RunHistory.UndoText(r, p, Find));

        var undone = history.Undo(r, Find, runner, explorer, expected);
        Assert.Equal(["undo-code:Reverted", "undo-tog:Reverted"], undone.Select(o => $"{o.Id}:{o.Kind}"));
        Assert.Equal(1, code.Reverts);
        Assert.Equal(2, explorer.Restarts);   // once after the Run, once after Undo
        Assert.Equal(4000000000u, reg.GetValue(K, "Dw"));
        Assert.Equal("mine", reg.GetValue(K, "Str"));
        Assert.Equal((RegistryValueKind.ExpandString, (object)@"%USERPROFILE%\mine"), reg.GetRaw(K, "Exp"));
        Assert.Equal(new byte[] { 255, 0 }, reg.GetValue(K, "Bin"));
        Assert.Equal(new[] { "a", "b" }, reg.GetValue(K, "Multi"));
        Assert.Null(reg.GetValue($@"{K}\Sub", "Missing"));
        // the user's own value now: the drift check leaves it; the record set aside, so nothing is left to undo
        Assert.False(expected.All().ContainsKey("undo-tog"));
        Assert.Null(history.Last());
        Assert.True(File.Exists(Path.ChangeExtension(r.Path, ".undone")));
    }

    [Fact]
    public void Undo_puts_back_only_an_entry_or_a_masks_bits()
    {
        var loaded = FixtureTweaks.Load(
        [
            FixtureTweaks.Create("undo-parts", name: "undo-parts name",
                registry:
                [
                    FixtureTweaks.ValueRow(K, "Dx", "String", "1", null, entry: "Swap"),
                    FixtureTweaks.ValueRow(K, "Mask", "Binary", new byte[] { 0x01 }, new byte[] { 0x0f }, mask: "0f"),
                ]),
        ]);
        Assert.Equal("", string.Join(" / ", loaded.Problems.Where(p => p.Level == "Error").Select(p => p.Message)));
        Tweak? Find(string id) => loaded.Tweaks.FirstOrDefault(t => t.Id == id);
        Assert.True(RunHistory.Undoable(Find("undo-parts")!));

        var reg = new RegistryEngine(_key.Paths);
        reg.SetValue(K, "Dx", "Swap=0;Hdr=1;", "String");
        reg.SetValue(K, "Mask", new byte[] { 0x3f }, "Binary");
        var ctx = new TweakContext(reg, new FakeSystem(), _files, _log);
        var remembered = new JsonRememberedState(Path.Combine(_dir, "state.json"));
        var explorer = new CountingExplorer();
        var runner = new Runner(ctx, new States(ctx, remembered), remembered, explorer);
        var history = new RunHistory(Path.Combine(_dir, "parts"), reg, _log);

        PlanItem[] plan = [new("undo-parts", TweakMode.Apply)];
        history.Record("Parts", new DateTime(2026, 12, 2, 10, 0, 0), plan, Find, () => runner.Run(plan, Find));
        Assert.Equal("Swap=1;Hdr=1;", reg.GetValue(K, "Dx"));
        Assert.Equal(new byte[] { 0x31 }, reg.GetValue(K, "Mask"));
        var r = history.Last()!;
        Assert.Equal(["Swap:0", "Mask:0f"], r.Before["undo-parts"].Select(x => x.Entry is not null ? $"{x.Entry}:{x.Data}" : $"{x.Name}:{x.Mask}"));

        // after the Run the neighbours change; Undo leaves them
        reg.SetValue(K, "Dx", "Swap=1;Hdr=0;Vrr=0;", "String");
        reg.SetValue(K, "Mask", new byte[] { 0x81 }, "Binary");
        var undone = history.Undo(r, Find, runner, explorer, null);
        Assert.Equal(["undo-parts:Reverted"], undone.Select(o => $"{o.Id}:{o.Kind}"));
        Assert.Equal("Swap=0;Hdr=0;Vrr=0;", reg.GetValue(K, "Dx"));
        Assert.Equal(new byte[] { 0x8f }, reg.GetValue(K, "Mask"));
    }

    [Fact]
    public void Entries_and_masks_are_read_and_written_as_the_PowerShell_app_does()
    {
        Assert.Equal("2", RegistryParts.EntryValue("A=1; b = 2 ;", "B"));
        Assert.Null(RegistryParts.EntryValue("A=1;", "C"));
        Assert.Equal("A=5;B=2;", RegistryParts.SetEntry("A=1;B=2;", "a", 5));
        Assert.Equal("A=1;C=0;", RegistryParts.SetEntry("A=1;", "C", "0"));
        Assert.Equal("B=2;", RegistryParts.SetEntry("A=1;B=2;", "A", null));
        Assert.Null(RegistryParts.SetEntry("A=1;", "A", null));
        Assert.Equal("A=1;", RegistryParts.SetEntry("", "A", "1"));
        Assert.Equal(new byte[] { 0xf0, 0x0f }, RegistryParts.Merge(new byte[] { 0xff, 0x00 }, new byte[] { 0x00, 0xff }, "0f,0f"));
        Assert.Equal(new byte[] { 0x0f, 0x00 }, RegistryParts.Masked(new byte[] { 0xff }, "0f,01"));
    }

    [Fact]
    public void Plans_by_each_ids_last_change_and_keeps_the_newest_ten()
    {
        var loaded = FixtureTweaks.Load(
        [
            FixtureTweaks.Create("plan-tog", name: "plan-tog name", registry: [FixtureTweaks.ValueRow(K, "A", "DWord", 0, 1)]),
            FixtureTweaks.Create("plan-code", name: "plan-code name", blocks: ["Apply", "Revert"], code: new Code()),
        ]);
        Tweak? Find(string id) => loaded.Tweaks.FirstOrDefault(t => t.Id == id);
        var r = new HistoryRecord("x", "Run", "", new Dictionary<string, IReadOnlyList<UndoRow>> { ["plan-tog"] = [] },
            [("plan-tog", TweakMode.Apply, OutcomeKind.Already), ("plan-code", TweakMode.Revert, OutcomeKind.Reverted),
             ("gone", TweakMode.Apply, OutcomeKind.Applied), ("plan-tog", TweakMode.Apply, OutcomeKind.Failed)]);
        var p = RunHistory.Plan(r, Find);
        Assert.Equal("||plan-code,gone", Lists(p));

        var history = new RunHistory(Path.Combine(_dir, "keep"), new RegistryEngine(_key.Paths), _log);
        for (var m = 1; m <= 12; m++) history.New($"Run {m}", new DateTime(2026, 1, m));
        Assert.Equal(RunHistory.Keep, Directory.GetFiles(history.Folder).Length);
        Assert.Equal("Run 12", history.Last()!.Name);
    }
}
