using System.Text.Json;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>
/// The drift check (X3): the rule against src\Core\State.ps1's Test-AkariDrift (Oracle/Export-Drift.ps1), an
/// expected.json the PowerShell app wrote read back here, the Runner recording what each setting should be, and the
/// drifted settings found and turned into a preset. Registry rows on a test key, files in a temp folder.
/// </summary>
public sealed class DriftTests : IDisposable
{
    private readonly TestKey _key = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-drift-{Guid.NewGuid():N}");
    private readonly MemorySourceFiles _files = new();

    public DriftTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _key.Dispose();
        Directory.Delete(_dir, true);
    }

    private static readonly (string Kind, string Mode, object? Value, string State, object? Current)[] Cases =
    [
        ("Toggle", "Revert", null, "Default", null), ("Toggle", "Revert", null, "Optimized", null), ("Choice", "Revert", null, "Custom", 5),
        ("Toggle", "Apply", null, "Optimized", null), ("Toggle", "Apply", null, "Custom", null), ("Toggle", "Apply", null, "Default", null),
        ("Choice", "Apply", null, "Optimized", 2), ("Choice", "Apply", 3, "Custom", 3), ("Choice", "Apply", 3, "Custom", "3"),
        ("Choice", "Apply", 3, "Optimized", 2), ("Choice", "Apply", 3, "Default", null), ("Choice", "Apply", "high", "Custom", "HIGH"),
        ("Toggle", "Apply", null, "Unknown", null), ("Choice", "Revert", null, "Unknown", null),
    ];

    private sealed class NoExplorer : IExplorer
    {
        public void Restart() { }
    }

    [Fact]
    public void The_runner_records_and_the_check_finds_what_went_back()
    {
        var loaded = FixtureTweaks.Load(
        [
            FixtureTweaks.Create("b-tog", name: "b-tog name", registry: [FixtureTweaks.ValueRow(@"HKCU:\Software\Akari\Game", "T", "DWord", 0, 1)]),
            FixtureTweaks.Create("a-cho", name: "a-cho name", kind: TweakKind.Choice, recommended: 2, @default: 1,
                choices: [FixtureTweaks.Choice(1, "One"), FixtureTweaks.Choice(2, "Two"), FixtureTweaks.Choice(3, "Three")],
                registry: [FixtureTweaks.ValueRow(@"HKCU:\Software\Akari\Game", "C", "DWord", null)]),
            FixtureTweaks.Create("c-act", name: "c-act name", kind: TweakKind.Action, blocks: ["Apply"]),
        ]);
        Assert.Equal("", string.Join(" / ", loaded.Problems.Where(p => p.Level == "Error").Select(p => $"{p.File}: {p.Message}")));
        var reg = new RegistryEngine(_key.Paths);
        var ctx = new TweakContext(reg, new FakeSystem(), _files, new MemoryLog());
        var remembered = new JsonRememberedState(Path.Combine(_dir, "state.json"));
        var store = new ExpectedStore(Path.Combine(_dir, "expected.json"));
        var states = new States(ctx, remembered);
        var runner = new Runner(ctx, states, remembered, new NoExplorer(), expected: store);
        Tweak T(string id) => loaded.Tweaks.Single(t => t.Id == id);

        Assert.Equal(OutcomeKind.Applied, runner.Run(T("b-tog"), TweakMode.Apply).Kind);
        Assert.Equal(OutcomeKind.Already, runner.Run(T("b-tog"), TweakMode.Apply).Kind);
        Assert.Equal(OutcomeKind.Applied, runner.Run(T("a-cho"), TweakMode.Apply, 3).Kind);
        Assert.Equal(OutcomeKind.Skipped, runner.Run(T("c-act"), TweakMode.Revert).Kind);
        var all = store.All();
        Assert.Equal(["a-cho", "b-tog"], all.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(3, all["a-cho"].Value);
        Assert.Empty(Drift.Find(loaded.Tweaks, all, states, new FakeSystem()));

        reg.SetValue(@"HKCU:\Software\Akari\Game", "T", 1, "DWord");
        reg.SetValue(@"HKCU:\Software\Akari\Game", "C", 2, "DWord");
        var drift = Drift.Find(loaded.Tweaks, store.All(), states, new FakeSystem());
        Assert.Equal(["a-cho=Apply:3:Optimized", "b-tog=Apply::Default"], drift.Select(d => $"{d.Id}={d.Mode}:{d.Value}:{d.State}"));

        var preset = Drift.ToPreset(drift);
        Assert.Equal(["a-cho:True:3", "b-tog:False:"], preset.Entries.Select(e => $"{e.Id}:{e.HasValue}:{e.Value}"));
        Assert.Equal(["a-cho:Apply:3", "b-tog:Apply:"], PresetStore.Resolve(preset, loaded.Tweaks).Items.Select(i => $"{i.Id}:{i.Mode}:{i.Value}"));

        // a Revert (here Already: Windows put it back) is expected Default from now on
        Assert.Equal(OutcomeKind.Already, runner.Run(T("b-tog"), TweakMode.Revert).Kind);
        Assert.Equal(TweakMode.Revert, store.All()["b-tog"].Mode);
        Assert.Equal(["a-cho"], Drift.Find(loaded.Tweaks, store.All(), states, new FakeSystem()).Select(d => d.Id));
    }
}
