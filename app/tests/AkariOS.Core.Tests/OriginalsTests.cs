using AkariOS.Core.Catalog;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

/// <summary>originals.json and "What it changes" on a test key.</summary>
public sealed class OriginalsTests : IDisposable
{
    private const string K = @"HKCU:\Software\AkariOrig";
    private readonly TestKey _key = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-orig-{Guid.NewGuid():N}");
    private readonly MemoryLog _log = new();
    private readonly MemorySourceFiles _files = new();
    private readonly RegistryEngine _reg;
    private readonly OriginalsStore _originals;

    public OriginalsTests()
    {
        _reg = new RegistryEngine(_key.Paths);
        _originals = new OriginalsStore(Path.Combine(_dir, "originals.json"), _reg);
    }

    public void Dispose()
    {
        _key.Dispose();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private sealed class NoExplorer : IExplorer
    {
        public void Restart() { }
    }

    private sealed class Code : ITweakCode
    {
        public void Apply(Tweak tweak, TweakContext c, object? value) { }
        public void Revert(Tweak tweak, TweakContext c, object? value) { }
        public void After(Tweak tweak, TweakContext c, TweakMode mode) { }
    }

    private (Runner Runner, TweakContext Context, Func<string, Tweak> Find) Load()
    {
        var loaded = FixtureTweaks.Load(
        [
            FixtureTweaks.Create("toggle", name: "toggle name",
                registry:
                [
                    FixtureTweaks.ValueRow(K, "Dw", "DWord", 1, 0),
                    FixtureTweaks.ValueRow(K, "Exp", "ExpandString", @"%TEMP%\on", null),
                    FixtureTweaks.ValueRow(K, "Bin", "Binary", "01,02", null),
                    FixtureTweaks.ValueRow(K, "Multi", "MultiString", new[] { "x" }, null),
                    FixtureTweaks.ValueRow($@"{K}\Sub", "Missing", "DWord", 4294967295u, null),
                ]),
            FixtureTweaks.Create("bad", name: "bad name",
                registry:
                [
                    FixtureTweaks.ValueRow(K, "A", "DWord", 1, null),
                    FixtureTweaks.ValueRow(K, "B", "DWord", "x", null),
                ]),
            FixtureTweaks.Create("code", name: "code name", blocks: ["Apply", "Revert"], code: new Code()),
            FixtureTweaks.Create("after", name: "after name", blocks: ["After"], registry: [FixtureTweaks.ValueRow(K, "After", "DWord", 1, null)], code: new Code()),
        ]);
        Assert.Empty(loaded.Problems);
        var ctx = new TweakContext(_reg, new FakeSystem(), _files, _log);
        var remembered = new JsonRememberedState(Path.Combine(_dir, "state.json"));
        return (new Runner(ctx, new States(ctx, remembered), remembered, new NoExplorer(), originals: _originals), ctx, id => loaded.Tweaks.Single(t => t.Id == id));
    }

    private void Mine()
    {
        _reg.SetValue(K, "Dw", 4000000000u, "DWord");
        _reg.SetValue(K, "Exp", @"%USERPROFILE%\mine", "ExpandString");
        _reg.SetValue(K, "Bin", new byte[] { 255, 0 }, "Binary");
        _reg.SetValue(K, "Multi", new[] { "a", "b" }, "MultiString");
    }

    [Fact]
    public void The_first_change_keeps_the_values_and_undo_puts_exactly_those_back()
    {
        var (runner, _, find) = Load();
        Mine();
        var t = find("toggle");
        Assert.Null(_originals.Get("toggle"));
        Assert.Equal(OutcomeKind.Applied, runner.Run(t, TweakMode.Apply).Kind);
        // later changes don't replace them
        Assert.Equal(OutcomeKind.Reverted, runner.Run(t, TweakMode.Revert).Kind);
        Assert.Equal(0u, _reg.GetValue(K, "Dw"));
        Assert.Equal(OutcomeKind.Applied, runner.Run(t, TweakMode.Apply).Kind);

        _originals.Undo("toggle");
        Assert.Equal(4000000000u, _reg.GetValue(K, "Dw"));
        Assert.Equal((RegistryValueKind.ExpandString, (object)@"%USERPROFILE%\mine"), _reg.GetRaw(K, "Exp"));
        Assert.Equal(new byte[] { 255, 0 }, _reg.GetValue(K, "Bin"));
        Assert.Equal(new[] { "a", "b" }, _reg.GetValue(K, "Multi"));
        Assert.Null(_reg.GetValue($@"{K}\Sub", "Missing"));
        Assert.Null(_originals.Get("toggle"));
        Assert.Throws<InvalidOperationException>(() => _originals.Undo("toggle"));
    }

    [Fact]
    public void Nothing_is_kept_when_the_change_failed_was_already_there_or_runs_code()
    {
        var (runner, _, find) = Load();
        Assert.Equal(OutcomeKind.Failed, runner.Run(find("bad"), TweakMode.Apply).Kind);
        Assert.Null(_reg.GetValue(K, "A"));
        _reg.SetValue(K, "Dw", 0u, "DWord");
        Assert.Equal(OutcomeKind.Already, runner.Run(find("toggle"), TweakMode.Revert).Kind);
        Assert.Equal(OutcomeKind.Applied, runner.Run(find("code"), TweakMode.Apply).Kind);
        Assert.Equal(OutcomeKind.Applied, runner.Run(find("after"), TweakMode.Apply).Kind);
        Assert.False(File.Exists(_originals.Path));
    }

    [Fact]
    public void A_row_gained_later_is_added_and_a_broken_file_is_set_aside()
    {
        var when = new DateTime(2026, 12, 1, 10, 0, 0);
        _originals.Keep("a", [new UndoRow(K, "One", false, "", null)], when);
        _originals.Keep("a", [new UndoRow(K, "one", true, "DWord", 5u), new UndoRow(K, "Two", true, "String", "t")], when.AddDays(1));
        var o = _originals.Get("a")!;
        Assert.Equal(["One:False", "Two:True"], o.Rows.Select(r => $"{r.Name}:{r.Exists}"));
        Assert.StartsWith("2026-12-01", o.When);

        File.WriteAllText(_originals.Path, "{ broken");
        Assert.Null(_originals.Get("a"));
        Assert.True(File.Exists(_originals.Path + ".bad"));
    }

    [Fact]
    public void Details_list_every_value_now_optimized_default_and_before()
    {
        var (runner, ctx, find) = Load();
        Mine();
        var t = find("toggle");
        var d = TweakDetails.Read(t, ctx, null, _originals);
        Assert.Equal((false, "", 5), (d.CanUndo, d.Note, d.Rows.Count));
        Assert.Equal(new DetailRow("Dw", K, "4000000000 (0xEE6B2800)", "1", "0", null), d.Rows[0]);
        Assert.Equal(new DetailRow("Exp", K, @"%USERPROFILE%\mine", @"%TEMP%\on", "Not set", null), d.Rows[1]);
        Assert.Equal(new DetailRow("Bin", K, "ff 00", "01 02", "Not set", null), d.Rows[2]);
        Assert.Equal(new DetailRow("Multi", K, "a, b", "x", "Not set", null), d.Rows[3]);
        Assert.Equal(new DetailRow("Missing", $@"{K}\Sub", "Not set", "4294967295 (0xFFFFFFFF)", "Not set", null), d.Rows[4]);

        runner.Run(t, TweakMode.Apply);
        d = TweakDetails.Read(t, ctx, null, _originals);
        Assert.True(d.CanUndo);
        Assert.Equal(("1", "4000000000 (0xEE6B2800)"), (d.Rows[0].Now, d.Rows[0].Before));
        Assert.Equal("Not set", d.Rows[4].Before);
        // put back by hand: nothing left to undo
        Mine();
        _reg.RemoveValue($@"{K}\Sub", "Missing");
        Assert.False(TweakDetails.Read(t, ctx, null, _originals).CanUndo);
    }

    [Fact]
    public void Code_is_said_not_listed()
    {
        var (_, ctx, find) = Load();
        var code = TweakDetails.Read(find("code"), ctx, null, _originals);
        Assert.Equal((0, TweakDetails.AllCode), (code.Rows.Count, code.Note));
        var after = TweakDetails.Read(find("after"), ctx, null, _originals);
        Assert.Equal((1, TweakDetails.SomeCode), (after.Rows.Count, after.Note));
    }

    /// <summary>Every real Tweak's details can be made (on an empty test key).</summary>
    [Fact]
    public void Every_tweak_has_details()
    {
        var files = new FolderSourceFiles(Repo.Root);
        var ctx = new TweakContext(_reg, new FakeSystem(), files, _log);
        foreach (var t in BuiltInCatalog.Load(new Dictionary<string, ITweakCode>()).Tweaks.Where(t => t.Kind is TweakKind.Toggle or TweakKind.Choice && t.EntryKind is null))
        {
            var d = TweakDetails.Read(t, ctx, States.DefaultOn(t, 26100), _originals);
            Assert.True(d.Rows.Count > 0 || d.Note == TweakDetails.AllCode, $"{t.Id}: {d.Note}");
            Assert.All(d.Rows, r => Assert.False(string.IsNullOrEmpty(r.Now) || string.IsNullOrEmpty(r.Applied) || string.IsNullOrEmpty(r.Default), $"{t.Id} {r.Name}"));
        }
    }
}
