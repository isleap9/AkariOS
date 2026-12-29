using System.Text.RegularExpressions;
using AkariOS.Core.Apps;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Runs;

/// <summary>What happened to one Tweak in a Run (Glossary: Outcome).</summary>
public enum OutcomeKind { Applied, Reverted, Already, Skipped, Failed }

public sealed record Outcome(string Id, TweakMode Mode, OutcomeKind Kind, bool Reboot = false, string Message = "")
{
    /// <summary>How long the change took (0 = not timed); not part of what makes two Outcomes equal.</summary>
    public double Seconds { get; init; }

    public bool Equals(Outcome? other) =>
        other is not null && (Id, Mode, Kind, Reboot, Message) == (other.Id, other.Mode, other.Kind, other.Reboot, other.Message);

    public override int GetHashCode() => HashCode.Combine(Id, Mode, Kind, Reboot, Message);
}

/// <summary>Thrown by a change Windows won't make and that is no fault (a capability that is part of Windows, a
/// restore point Windows keeps one a day of): the Runner reports Skipped with its message, not Failed.</summary>
public sealed class SkippedException(string message) : Exception(message);

/// <summary>One change of a Run: Apply or Revert, a Choice's value (null = Recommended), its preset Phase (index).</summary>
public sealed record PlanItem(string Id, TweakMode Mode, object? Value = null, int Phase = 0);

/// <summary>How far a Run is (the status bar: "label (n of total): step").</summary>
public sealed record RunProgress(int Done, int Total, string Step);

/// <summary>SafeMode Tweaks outside Safe Mode: a Run in phases restarts into Safe Mode for them and back (SafeModeHandoff).</summary>
public interface ISafeModeHandoff
{
    void Start(IReadOnlyList<PlanItem> items);
}

/// <summary>
/// Applies or Reverts Tweaks and returns one Outcome per item (src/Core/Runner.ps1): Applied / Reverted, Already
/// (its State already matches), Skipped (a Requires unmet, an Action's Revert, a restart that has to wait) or Failed.
/// A Failed Tweak never stops the Run. Changes that restart the PC run last, after Explorer's restart, one per Run;
/// Explorer restarts once when a Tweak with Explorer = $true was Applied or Reverted; SafeMode Tweaks outside Safe
/// Mode get their Prepare now and go to the handoff.
/// </summary>
public sealed partial class Runner(TweakContext context, States states, IRememberedState remembered, IExplorer explorer,
    ISafeModeHandoff? safeMode = null, Func<bool>? inSafeMode = null, ExpectedStore? expected = null, OriginalsStore? originals = null)
{
    /// <summary>expected.json (X3): what each Toggle and Choice should be, for the drift check; a failure to write it
    /// is only logged.</summary>
    private void Expect(Tweak t, TweakMode mode, object? value)
    {
        if (expected is null) return;
        try { expected.Set(t, mode, value, context.Services.UtcNow().ToLocalTime()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.WriteFile($"expected.json: {e.Message}"); }
    }

    // the values before a change, for Undo (native only); one that can't be read is only not kept
    private IReadOnlyList<UndoRow>? Capture(Tweak t)
    {
        try { return originals?.Capture(t); }
        catch (Exception e) { Log.WriteFile($"originals.json: {t.Id}: {e.Message}"); return null; }
    }

    private void Keep(Tweak t, IReadOnlyList<UndoRow>? before)
    {
        if (before is null) return;
        try { originals!.Keep(t.Id, before, context.Services.UtcNow().ToLocalTime()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.WriteFile($"originals.json: {t.Id}: {e.Message}"); }
    }

    private IAkariLog Log => context.Log;

    private static Outcome Outcome(Tweak t, TweakMode mode, OutcomeKind kind, bool reboot = false, string message = "") =>
        new(t.Id, mode, kind, reboot, message);

    /// <summary>Why the native app can't run it yet, or null (its C# still to come).</summary>
    public static string? NotNative(Tweak t)
    {
        if (!t.Native) return "only the PowerShell app can run it yet (its C# is still to come)";
        return null;
    }

    /// <summary>One Tweak (Invoke-AkariTweak). Value: Apply a Choice to this value instead of its Recommended one.</summary>
    public Outcome Run(Tweak t, TweakMode mode, object? value = null)
    {
        if (value is not null && t.Kind != TweakKind.Choice)
        {
            Log.Write($"Failed: {t.Name} (Value is only for Choices)");
            return Outcome(t, mode, OutcomeKind.Failed, message: "Value is only for Choices");
        }
        if (Requirements.Check(t, context.System) is { } why)
        {
            Log.Write($"Skipped: {t.Name} ({why})");
            return Outcome(t, mode, OutcomeKind.Skipped, message: why);
        }
        if (t.Kind == TweakKind.Action && mode == TweakMode.Revert)
        {
            Log.Write($"Skipped: {t.Name} (Action has no Revert)");
            return Outcome(t, mode, OutcomeKind.Skipped, message: "Action has no Revert");
        }
        if (NotNative(t) is { } missing)
        {
            Log.Write($"Failed: {t.Name} ({missing})");
            return Outcome(t, mode, OutcomeKind.Failed, message: missing);
        }

        var want = mode == TweakMode.Apply ? TweakState.Optimized : TweakState.Default;
        if (IsAlready(t, mode, value, want))
        {
            Log.Write($"Already: {t.Name}");
            Expect(t, mode, value);
            return Outcome(t, mode, OutcomeKind.Already);
        }

        var before = Capture(t);
        try { Change(t, mode, value); if (t.Category == "Visual effects") AkariOS.Core.Machine.VisualEffectsLive.Apply(context); }
        catch (SkippedException e)
        {
            Log.Write($"Skipped: {t.Name} ({e.Message})");
            return Outcome(t, mode, OutcomeKind.Skipped, message: e.Message);
        }
        catch (Exception e)
        {
            Log.Write($"Failed: {t.Name}: {e.Message}");
            return Outcome(t, mode, OutcomeKind.Failed, message: e.Message);
        }
        if (t.Kind == TweakKind.Toggle && !t.Has("Detect") && t.Registry is null && !t.RowsAreCode) remembered.Set(t.Id, mode == TweakMode.Apply);
        Expect(t, mode, value);
        Keep(t, before);
        var done = mode == TweakMode.Apply ? OutcomeKind.Applied : OutcomeKind.Reverted;
        Log.Write($"{done}: {t.Name}");
        return Outcome(t, mode, done, t.Reboot);
    }

    private bool IsAlready(Tweak t, TweakMode mode, object? value, TweakState want)
    {
        if (value is not null && mode == TweakMode.Apply)
        {
            object? current;
            try { current = states.ChoiceValue(t); } catch (Exception) { current = null; }
            return current is not null && RegistryEngine.Matches(current, value);
        }
        if (t.Kind != TweakKind.Action) return states.Of(t) == want;
        // an Entry or a winget app: the engine's Detect
        if (AppKinds.Handles(t))
        {
            try { return AppKinds.Done(t, context); } catch (Exception) { return false; }
        }
        // an Action's Detect: already done (e.g. the app is already removed)
        if (!t.Has("Detect") || t.Code is null) return false;
        try { return t.Code.Detect(t, context) == TweakState.Optimized; } catch (Exception) { return false; }
    }

    private void Change(Tweak t, TweakMode mode, object? value)
    {
        if (AppKinds.Handles(t))
        {
            AppKinds.Apply(t, context);
            return;
        }
        if (t.Kind == TweakKind.Choice)
        {
            var v = mode == TweakMode.Revert ? states.DefaultFor(t) : value ?? t.Recommended;
            if (t.Has("Value"))
            {
                // a Choice over many settings: its C# sets the picked value, or puts the Windows default back
                if (mode == TweakMode.Apply) t.Code!.Apply(t, context, v);
                else t.Code!.Revert(t, context, v);
                return;
            }
            var row = t.Registry![0];
            if (v is null) context.Registry.RemoveValue(row.Path, row.Name!);
            else context.Registry.SetValue(row.Path, row.Name!, v, row.Type ?? "DWord");
            return;
        }
        var rows = t.RowsAreCode ? t.Code!.Rows(t, context) : t.Registry;
        if (rows is { Count: > 0 })
        {
            context.Registry.InvokeWhole(rows, mode, context.System.Build);
            // a registry Toggle's After: one more step after the values, both ways
            if (t.Has("After")) t.Code!.After(t, context, mode);
            return;
        }
        if (mode == TweakMode.Apply) t.Code!.Apply(t, context, null);
        else t.Code!.Revert(t, context, null);
    }

    /// <summary>A SafeMode Tweak's Prepare (Invoke-AkariPrepare): null when it went well or there is none, else its Failed Outcome.</summary>
    public Outcome? Prepare(Tweak t, TweakMode mode)
    {
        if (!t.Has("Prepare")) return null;
        Log.Write($"Getting ready for Safe Mode: {t.Name}");
        try
        {
            if (t.Code is null) throw new NotSupportedException(NotNative(t));
            t.Code.Prepare(t, context, mode);
            return null;
        }
        catch (Exception e)
        {
            Log.Write($"Failed: {t.Name}: {e.Message}");
            return Outcome(t, mode, OutcomeKind.Failed, message: e.Message);
        }
    }

    // a block that restarts the PC or sets the next boot to Safe Mode: nothing after it in the same Run would run
    [GeneratedRegex(@"(?im)\bshutdown(\.exe)?\s+(/|-)r\b|\bRestart-Computer\b|\bbcdedit\b[^\r\n]*\bsafeboot\s+(minimal|network)\b")]
    private static partial Regex RestartPattern();

    /// <summary>True when running it restarts the PC (Test-AkariRestarts): Restarts on Apply, or its block does it.</summary>
    public static bool Restarts(Tweak t, TweakMode mode)
    {
        return mode == TweakMode.Apply ? t.Restarts : t.RestartsRevert;

    }

    /// <summary>
    /// A Run from a plan (Invoke-AkariPlan): one Outcome per item, in this order: the changes now, Explorer's
    /// restart, the Safe Mode Prepares and handoff, else the one change that restarts the PC. Each Outcome is handed
    /// over as it comes too (a change that restarts the PC may never hand back).
    /// </summary>
    public IReadOnlyList<Outcome> Run(IEnumerable<PlanItem> items, Func<string, Tweak?> find, IProgress<RunProgress>? progress = null, Action<Outcome>? each = null)
    {
        var outcomes = new List<Outcome>();
        void Add(Outcome o)
        {
            outcomes.Add(o);
            each?.Invoke(o);
        }
        var now = new List<(PlanItem Item, Tweak? Tweak)>();
        var last = new List<(PlanItem Item, Tweak Tweak)>();
        var safe = new List<(PlanItem Item, Tweak Tweak)>();
        var inSafe = inSafeMode?.Invoke() ?? false;
        foreach (var i in items)
        {
            var t = find(i.Id);
            if (t != null && t.SafeMode && !inSafe && !(t.Kind == TweakKind.Action && i.Mode == TweakMode.Revert) && Requirements.Check(t, context.System) is null
                && (t.Kind == TweakKind.Action || states.Of(t) != (i.Mode == TweakMode.Revert ? TweakState.Default : TweakState.Optimized)))
                safe.Add((i, t));
            else if (t != null && Restarts(t, i.Mode)) last.Add((i, t));
            else now.Add((i, t));
        }
        var total = now.Count + safe.Count + Math.Min(1, last.Count);
        var done = 0;
        var restartExplorer = false;
        // several Store apps, Optional features or Windows features to remove: what is on the PC read once
        var apps = context.Services.Apps;
        List<string> Several(string kind)
        {
            var names = now.Where(x => x.Item.Mode == TweakMode.Apply && x.Tweak?.EntryKind?.Name == kind).Select(x => x.Tweak!.Package ?? "").Where(n => n.Length > 0).ToList();
            return names.Count > 1 ? names : [];
        }
        var (appx, capabilities, features) = (Several("AppxRemove"), Several("CapabilityRemove"), Several("FeatureDisable"));
        var batch = apps is not null && appx.Count + capabilities.Count + features.Count > 0;
        var lastAppx = now.FindLastIndex(x => x.Tweak?.EntryKind?.Name == "AppxRemove");
        try
        {
            if (batch) apps!.StartBatch(appx, capabilities, features);
            for (var n = 0; n < now.Count; n++)
            {
                var (i, t) = now[n];
                progress?.Report(new RunProgress(done, total, t?.Name ?? i.Id));
                done++;
                if (t is null)
                {
                    Log.Write($"Failed: {i.Id} (unknown tweak id)");
                    Add(new Outcome(i.Id, i.Mode, OutcomeKind.Failed, Message: "Unknown tweak id"));
                    continue;
                }
                var o = Timed(t, i);
                if (t.Explorer && o.Kind is OutcomeKind.Applied or OutcomeKind.Reverted) restartExplorer = true;
                Add(o);
                if (batch && n == lastAppx) apps!.CompleteAppBatch();
            }
        }
        finally { if (batch) apps!.StopBatch(); }
        if (restartExplorer)
        {
            progress?.Report(new RunProgress(done, total, "Restarting Explorer"));
            Log.Write("Restarting Explorer");
            explorer.Restart();
        }
        // what the Safe Mode Tweaks need first (normal mode, network up); one whose Prepare failed stays here
        foreach (var x in safe.ToList())
        {
            progress?.Report(new RunProgress(done, total, x.Tweak.Name));
            done++;
            if (Prepare(x.Tweak, x.Item.Mode) is { } failed) { Add(failed); safe.Remove(x); }
        }
        if (safe.Count > 0)
        {
            // Safe Mode is the restart: the restarting Tweaks wait for another Run
            foreach (var (i, t) in last)
            {
                Log.Write($"Skipped: {t.Name} (it restarts the PC: select it again after Safe Mode)");
                Add(Outcome(t, i.Mode, OutcomeKind.Skipped, message: "restarts the PC: run it after Safe Mode"));
            }
            if (safeMode is null)
            {
                foreach (var (i, t) in safe)
                {
                    Log.Write($"Failed: {t.Name} (needs Safe Mode, which this engine can't restart into)");
                    Add(Outcome(t, i.Mode, OutcomeKind.Failed, message: "needs Safe Mode, which this engine can't restart into"));
                }
                return outcomes;
            }
            foreach (var (i, t) in safe)
            {
                Log.Write($"In Safe Mode: {t.Name}");
                Add(Outcome(t, i.Mode, i.Mode == TweakMode.Revert ? OutcomeKind.Reverted : OutcomeKind.Applied, true, "in Safe Mode, after the restart"));
            }
            progress?.Report(new RunProgress(total, total, "Restarting into Safe Mode"));
            safeMode.Start(safe.Select(x => x.Item).ToList());
            return outcomes;
        }
        // only one can run: once it starts the restart, Windows refuses to start anything else
        for (var n = 0; n < last.Count; n++)
        {
            var (i, t) = last[n];
            if (n == 0)
            {
                progress?.Report(new RunProgress(done, total, t.Name));
                Log.Write($"Last: {t.Name} (restarts the PC)");
                Add(Timed(t, i));
            }
            else
            {
                Log.Write($"Skipped: {t.Name} (it restarts the PC too: select it again after this restart)");
                Add(Outcome(t, i.Mode, OutcomeKind.Skipped, message: "restarts the PC too: run it after this restart"));
            }
        }
        return outcomes;
    }

    // Invoke-AkariTimedTweak
    private Outcome Timed(Tweak t, PlanItem i)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var o = Run(t, i.Mode, i.Value);
        return o with { Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1) };
    }

    /// <summary>
    /// Get-AkariDryRunLines: what a plan would do, reading States only (nothing is changed): one line per item,
    /// "id  State -> Target" (or just its State when already there), "id  runs" / "skipped: Action has no Revert" for
    /// an Action, a skipped Requires, or "id  unknown".
    /// </summary>
    public IReadOnlyList<string> DryRunLines(IEnumerable<PlanItem> items, Func<string, Tweak?> find)
    {
        var lines = new List<string>();
        foreach (var i in items)
        {
            var t = find(i.Id);
            if (t is null) { lines.Add($"{i.Id}  unknown"); continue; }
            if (Requirements.Check(t, context.System) is { } need) { lines.Add($"{i.Id}  skipped: {need}"); continue; }
            if (t.Kind == TweakKind.Action)
            {
                lines.Add($"{i.Id}  {(i.Mode == TweakMode.Revert ? "skipped: Action has no Revert" : "runs")}");
                continue;
            }
            var target = i.Mode == TweakMode.Revert ? "Default" : DataValues.Truthy(i.Value) ? DataValues.Text(i.Value) ?? "" : "Optimized";
            var now = states.Of(t).ToString();
            lines.Add(now == target ? $"{i.Id}  {now}" : $"{i.Id}  {now} -> {target}");
        }
        return lines;
    }

    /// <summary>A Run with one Mode for every id (the CLI's --apply / --revert).</summary>
    public IReadOnlyList<Outcome> Run(IEnumerable<string> ids, TweakMode mode, Func<string, Tweak?> find, IProgress<RunProgress>? progress = null) =>
        Run(ids.Select(id => new PlanItem(id, mode)), find, progress);
}
