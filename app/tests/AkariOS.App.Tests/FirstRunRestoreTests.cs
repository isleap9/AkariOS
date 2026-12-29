using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Settings;
using AkariOS.Framework.Services;

namespace AkariOS.App.Tests;

/// <summary>The first launch's restore point offer (FirstRunRestore), as Winhance's first-launch prompt.</summary>
public sealed class FirstRunRestoreTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private sealed class Settings : ISettingsService
    {
        public Dictionary<string, object?> Values { get; } = [];
        public Task<T?> GetAsync<T>(string key, T? defaultValue = default) =>
            Task.FromResult(Values.TryGetValue(key, out var v) ? (T?)v : defaultValue);
        public Task SetAsync<T>(string key, T value) { Values[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key) { Values.Remove(key); return Task.CompletedTask; }
    }

    private AppTest Make() => _h.Make(AppHarness.Fixtures());

    private static FirstRunRestore Offer(AppTest t, Settings settings) => new(t.Engine, t.Work, t.Dialogs, settings, t.Shell);

    [Fact]
    public async Task First_launch_asks_and_creates_one_native_restore_point_then_never_again()
    {
        var t = Make();
        var settings = new Settings();
        t.Dialogs.Answers.Enqueue("Create Restore Point");
        await Offer(t, settings).OfferAsync();
        var name = Assert.Single(t.Backup.Created);
        Assert.StartsWith("AkariOS - ", name);
        Assert.Equal(FirstRunRestore.Message, t.Dialogs.Asked[0]);
        Assert.Equal(FirstRunRestore.SuccessMessage, t.Dialogs.Asked[1]);
        Assert.Equal(true, settings.Values[FirstRunRestore.Key]);
        Assert.False(t.Shell.IsBusy);

        // next launch: nothing is asked or created again
        var again = Offer(t, settings);
        await again.OfferAsync();
        Assert.Equal(2, t.Dialogs.Asked.Count);
        Assert.Single(t.Backup.Created);
    }

    [Fact]
    public async Task An_existing_AkariOS_restore_point_skips_the_offer()
    {
        var t = Make();
        var settings = new Settings();
        t.Points.Points.Add(new Core.Runs.RestorePoint("AkariOS - 2026-12-29 10:00:00", DateTime.Now, 1));
        await Offer(t, settings).OfferAsync();
        Assert.Empty(t.Dialogs.Asked);
        Assert.Empty(t.Backup.Created);
        Assert.Equal(true, settings.Values[FirstRunRestore.Key]);
        Assert.Contains(FirstRunRestore.ExistingNote, t.Engine.Log is MemoryLog l ? string.Join("\n", l.Lines) : "");
    }

    [Fact]
    public async Task A_restore_point_made_by_something_else_still_offers_one()
    {
        var t = Make();
        var settings = new Settings();
        t.Points.Points.Add(new Core.Runs.RestorePoint("Windows Update", DateTime.Now, 1));
        t.Dialogs.Answers.Enqueue("Skip");
        await Offer(t, settings).OfferAsync();
        Assert.Equal([FirstRunRestore.Message], t.Dialogs.Asked);
    }

    [Fact]
    public async Task Skip_remembers_the_offer_and_creates_nothing()
    {
        var t = Make();
        var settings = new Settings();
        t.Dialogs.Answers.Enqueue("Skip");
        await Offer(t, settings).OfferAsync();
        Assert.Empty(t.Backup.Created);
        Assert.Equal(true, settings.Values[FirstRunRestore.Key]);
        Assert.Equal([FirstRunRestore.Message], t.Dialogs.Asked);
        Assert.Contains("First run: restore point skipped", t.Engine.Log is MemoryLog l ? l.Lines : []);
    }

    [Fact]
    public async Task A_failed_restore_point_whose_run_turned_protection_on_asks_whether_to_turn_it_back_off()
    {
        var t = Make();
        var settings = new Settings();
        t.Backup.Answer = new RestorePointOutcome(false, "System Restore is turned off.", TurnedOnSystemRestore: true);
        t.Dialogs.Answers.Enqueue("Create Restore Point");
        t.Dialogs.Answers.Enqueue("Turn it back off");
        await Offer(t, settings).OfferAsync();
        Assert.Equal(1, t.Backup.TurnedOff);
        Assert.Contains("System Restore is turned off.", t.Dialogs.Asked[^1]);
        Assert.Contains(FirstRunRestore.ProtectionQuestion, t.Dialogs.Asked[^1]);
        Assert.False(t.Shell.IsBusy);
    }

    [Fact]
    public async Task A_failed_restore_point_can_keep_protection_on()
    {
        var t = Make();
        var settings = new Settings();
        t.Backup.Answer = new RestorePointOutcome(false, "Disk is full.", TurnedOnSystemRestore: true);
        t.Dialogs.Answers.Enqueue("Create Restore Point");
        t.Dialogs.Answers.Enqueue("Keep it on");
        await Offer(t, settings).OfferAsync();
        Assert.Equal(0, t.Backup.TurnedOff);
    }

    [Fact]
    public async Task A_failure_without_turning_protection_on_is_only_reported()
    {
        var t = Make();
        var settings = new Settings();
        t.Backup.Answer = new RestorePointOutcome(false, "Disk is full.");
        t.Dialogs.Answers.Enqueue("Create Restore Point");
        await Offer(t, settings).OfferAsync();
        Assert.Equal(0, t.Backup.TurnedOff);
        Assert.Equal(FirstRunRestore.FailureMessage + "\n\nDisk is full.", t.Dialogs.Asked[^1]);
    }
}
