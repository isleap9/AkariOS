using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;
using AkariOS.Catalog.Optimize.Power;

namespace AkariOS.Catalog.Tests.Optimize;

/// <summary>N8's power setting Choices (src/Tweaks/Optimize/Power, PowerSettings.cs) on a test key and a powercfg fake.</summary>
public sealed class NativePowerTests : IDisposable
{
    private readonly TweakHarness _h = new();

    public void Dispose() => _h.Dispose();

    private static readonly Lazy<LoadResult> Embedded = new(() => BuiltInCatalog.Load(CatalogAssembly.Codes));

    private static Tweak Find(string id) => Embedded.Value.Tweaks.First(t => t.Id == id);

    private TweakState State(string id) => _h.Engine.States.Of(Find(id));

    private Outcome Run(string id, TweakMode mode, object? value = null) => _h.Engine.Runner.Run(Find(id), mode, value);

    private const string Display = "power-display-timeout";
    private const string Video = "7516b95f-f776-4464-8c53-06167f40cc99";
    private const string Idle = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";
    private const string Copied = "99999999-9999-9999-9999-999999999999";

    /// <summary>powercfg /qh's answer for a setting holding these indexes (the range lines first, as it prints them).</summary>
    private void Holds(int ac, int dc) => _h.PowerCfg.Answer = a => a[0] == "/qh"
        ? ["    Minimum Possible Setting: 0x00000000", "    Maximum Possible Setting: 0xffffffff", $"    Current AC Power Setting Index: 0x{ac:x8}", $"    Current DC Power Setting Index: 0x{dc:x8}"]
        : [];

    private void Plan(string guid) => _h.Set($@"{PowerSettings.PowerKey}\User\PowerSchemes", "ActivePowerScheme", guid, "String");

    private void PlanDefaults(string plan, int ac, int dc)
    {
        var k = $@"{PowerSettings.PowerKey}\PowerSettings\{Video}\{Idle}\DefaultPowerSchemeValues\{plan}";
        _h.Set(k, "ACSettingIndex", ac, "DWord");
        _h.Set(k, "DCSettingIndex", dc, "DWord");
    }

    [Fact]
    public void Every_setting_is_a_choice_in_optimize_power_plan_with_its_class()
    {
        var files = Embedded.Value.Tweaks.Where(t => PowerSettings.Table.ContainsKey(t.Id)).ToList();
        Assert.Equal(PowerSettings.Table.Keys.Order(), files.Select(t => t.Id).Order());
        Assert.All(files, t =>
        {
            Assert.Equal(("Optimize", "Power plan", TweakKind.Choice), (t.Section, t.Category, t.Kind));
            Assert.Equal(PowerSettings.DefaultValue, t.Default);
            Assert.Contains(t.Choices, c => Equals(c.Value, PowerSettings.DefaultValue));
            Assert.True(t.Native, t.Id);
        });
    }

    [Fact]
    public void A_value_both_ways_reads_as_that_choice()
    {
        Plan(PowerSettings.Balanced);
        PlanDefaults(PowerSettings.Balanced, 600, 300);
        Holds(600, 600);
        Assert.Equal("600", Find(Display).Code!.ChoiceValue(Find(Display), _h.Engine.Context));
        Assert.Equal(TweakState.Optimized, State(Display));
        Assert.Equal("powercfg /qh scheme_current 7516b95f-f776-4464-8c53-06167f40cc99 3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e", _h.PowerCfg.Calls[0]);
    }

    [Fact]
    public void The_plans_defaults_read_as_default_and_anything_else_as_custom()
    {
        Plan(PowerSettings.Balanced);
        PlanDefaults(PowerSettings.Balanced, 600, 300);
        Holds(600, 300);
        Assert.Equal(TweakState.Default, State(Display));
        Holds(1200, 300);
        Assert.Equal(TweakState.Custom, State(Display));
    }

    [Fact]
    public void Unknown_when_powercfg_does_not_know_the_setting()
    {
        _h.PowerCfg.Answer = _ => ["The power scheme, subgroup or setting specified does not exist."];
        Assert.Equal(TweakState.Unknown, State(Display));
    }

    [Fact]
    public void Apply_writes_the_value_plugged_in_and_on_battery_then_reactivates_the_plan()
    {
        var o = Run(Display, TweakMode.Apply, "0");
        Assert.Equal(OutcomeKind.Applied, o.Kind);
        Assert.Equal([
            $"powercfg /setacvalueindex scheme_current {Video} {Idle} 0",
            $"powercfg /setdcvalueindex scheme_current {Video} {Idle} 0",
            "powercfg /setactive scheme_current",
        ], _h.PowerCfg.Calls.Where(c => !c.StartsWith("powercfg /qh", StringComparison.Ordinal)));
    }

    [Fact]
    public void Revert_puts_back_the_plans_own_defaults_from_its_user_default_key_first()
    {
        Plan(PowerSettings.Balanced);
        PlanDefaults(PowerSettings.Balanced, 600, 300);
        var own = $@"{PowerSettings.PowerKey}\User\Default\PowerSchemes\{PowerSettings.Balanced}\{Video}\{Idle}";
        _h.Set(own, "ACSettingIndex", 900, "DWord");
        _h.Set(own, "DCSettingIndex", 120, "DWord");
        Run(Display, TweakMode.Revert);
        Assert.Contains($"powercfg /setacvalueindex scheme_current {Video} {Idle} 900", _h.PowerCfg.Calls);
        Assert.Contains($"powercfg /setdcvalueindex scheme_current {Video} {Idle} 120", _h.PowerCfg.Calls);
    }

    [Fact]
    public void A_copied_plan_takes_balanceds_defaults()
    {
        Plan(Copied);
        PlanDefaults(PowerSettings.Balanced, 600, 300);
        PlanDefaults("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", 900, 600);
        Run(Display, TweakMode.Apply, PowerSettings.DefaultValue);
        Assert.Contains($"powercfg /setacvalueindex scheme_current {Video} {Idle} 600", _h.PowerCfg.Calls);
        Assert.Contains($"powercfg /setdcvalueindex scheme_current {Video} {Idle} 300", _h.PowerCfg.Calls);
    }

    [Fact]
    public void Revert_fails_when_windows_keeps_no_default()
    {
        Plan(Copied);
        Assert.Equal(OutcomeKind.Failed, Run(Display, TweakMode.Revert).Kind);
        Assert.DoesNotContain(_h.PowerCfg.Calls, c => c.Contains("/setacvalueindex", StringComparison.Ordinal));
    }
}
