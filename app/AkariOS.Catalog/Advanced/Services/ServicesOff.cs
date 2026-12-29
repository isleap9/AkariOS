using System.Globalization;
using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Advanced.Services;

/// <summary>src/Tweaks/Advanced/Services/ServicesOff.ps1 (and Files/ServiceRows.ps1): a Choice over the start types
/// of Files/services.psd1, read from the file: AkariOS (its own rows: as One-click, the print spooler on Manual; what the others set undone), Light and Manual (ZOICWARE), Default (Windows'). Only the
/// services this Windows has. Written as TrustedInstaller (many service keys are protected), then as admin for what
/// that missed. No Safe Mode: FR33THY's Off is its own SafeMode Tweak, advanced-services-all-off (ServicesAllOff),
/// which shares these helpers; Off applied reads as none of this Choice's picks.</summary>
[TweakCode("advanced-services-off")]
public sealed class ServicesOff : ITweakCode
{
    public static IReadOnlyList<string> Picks { get; } = ["Default", "Off", "Light", "Manual"];

    /// <summary>Get-ServiceRows: the Start rows of a pick (Value = its start type, Default = Windows').</summary>
    public static IReadOnlyList<RegistryRow> Rows(Tweak tweak, TweakContext c, string pick)
    {
        var d = CatalogData.File($"{TweakContext.FolderOf(tweak)}/Files/services.psd1")
            ?? throw new InvalidOperationException("services.psd1 can't be read");
        var light = DataValues.AsList(d.Get("Light")).Select(DataValues.Text).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var manual = DataValues.AsList(d.Get("Manual")).Select(DataValues.Text).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = new List<RegistryRow>();
        foreach (var s in DataValues.AsList(d.Get("Services")).OfType<DataMap>())
        {
            var name = DataValues.Text(s.Get("Name"))!;
            var def = Convert.ToInt32(s.Get("Default"), CultureInfo.InvariantCulture);
            var v = pick switch
            {
                "Off" => s.Get("Off") is { } off ? Convert.ToInt32(off, CultureInfo.InvariantCulture) : def,
                "Light" => light.Contains(name) ? 4 : def,
                "Manual" => manual.Contains(name) ? 3 : def,
                _ => def,
            };
            var path = $@"{ServiceStart.Root}\{name}";
            if (c.Registry.KeyExists(path)) rows.Add(new RegistryRow(path, "Start", "DWord", v, OsValue.Both(def), false));
        }
        return rows;
    }

    /// <summary>Get-AkariOSServiceRows: the AkariOS pick's own rows, the few services it sets.</summary>
    public static IReadOnlyList<RegistryRow> AkariOSRows(Tweak tweak, TweakContext c)
    {
        var d = CatalogData.File($"{TweakContext.FolderOf(tweak)}/Files/services.psd1")
            ?? throw new InvalidOperationException("services.psd1 can't be read");
        return [.. DataValues.AsList(d.Get("AkariOS")).OfType<DataMap>()
            .Select(a => new RegistryRow($@"{ServiceStart.Root}\{DataValues.Text(a.Get("Name"))}", "Start", "DWord", Convert.ToInt32(a.Get("Start"), CultureInfo.InvariantCulture),
                OsValue.Both(Convert.ToInt32(a.Get("Default"), CultureInfo.InvariantCulture)), false))
            .Where(r => c.Registry.KeyExists(r.Path))];
    }

    /// <summary>Get-ServiceUndoRows: the rows Off, Light or Manual set, where more than half of that pick's changes are
    /// there, at their Default; any other start type is the PC's own and stays.</summary>
    public static IReadOnlyList<RegistryRow> UndoRows(Tweak tweak, TweakContext c)
    {
        var seen = AkariOSRows(tweak, c).Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var undo = new List<RegistryRow>();
        foreach (var pick in Picks.Where(p => p != "Default"))
        {
            var set = Rows(tweak, c, pick).Where(r => !Equals(r.Value, r.Default.For(c.System.Build))).ToList();
            var there = set.Where(r => Is(c, r)).ToList();
            if (there.Count * 2 <= set.Count) continue;
            undo.AddRange(there.Where(r => seen.Add(r.Path)).Select(r => r with { Value = r.Default.For(c.System.Build) }));
        }
        return undo;
    }

    private static bool Is(TweakContext c, RegistryRow r) => RegistryEngine.Matches(c.Registry.GetValue(r.Path, "Start"), r.Value);

    /// <summary>Get-ServicePick: the pick every row is at now (Off too; AkariOS: its own rows are), or null (a start
    /// type changed by hand).</summary>
    public static string? Pick(Tweak tweak, TweakContext c)
    {
        var now = Rows(tweak, c, "Default").ToDictionary(r => r.Path, r => c.Registry.GetValue(r.Path, "Start"), StringComparer.OrdinalIgnoreCase);
        if (Picks.FirstOrDefault(p => Rows(tweak, c, p).All(r => RegistryEngine.Matches(now[r.Path], r.Value))) is { } pick) return pick;
        var own = AkariOSRows(tweak, c);
        return own.Count > 0 && own.All(r => Is(c, r)) ? "AkariOS" : null;
    }

    /// <summary>The Choice's Value block: the pick, Off (advanced-services-all-off's) read as none of its picks.</summary>
    public object? ChoiceValue(Tweak tweak, TweakContext c) => Pick(tweak, c) is { } p && p != "Off" ? p : null;

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var pick = DataValues.Text(value) ?? "Default";
        // an old preset's Off: its own Tweak now, in Safe Mode
        if (pick is not ("AkariOS" or "Light" or "Manual" or "Default"))
            throw new InvalidOperationException($"unknown value {pick} (FR33THY's Off is advanced-services-all-off)");
        Set(tweak, c, pick);
    }

    public void Revert(Tweak tweak, TweakContext c, object? value) => Set(tweak, c, "Default");

    /// <summary>Set-ServicePick (Default after AkariOS: its CDPUserSvc too; any other time that one is One-click's): as
    /// TrustedInstaller, then as admin for what that missed.</summary>
    public static void Set(Tweak tweak, TweakContext c, string pick)
    {
        var rows = pick == "AkariOS" ? [.. AkariOSRows(tweak, c), .. UndoRows(tweak, c)] : Rows(tweak, c, pick).ToList();
        if (pick == "Default" && Pick(tweak, c) == "AkariOS")
            rows.AddRange(AkariOSRows(tweak, c).Where(a => !rows.Any(r => string.Equals(r.Path, a.Path, StringComparison.OrdinalIgnoreCase)))
                .Select(r => r with { Value = r.Default.For(c.System.Build) }).ToList());
        c.Registry.Invoke(rows, TweakMode.Apply, c.System.Build, asTrusted: true);
        foreach (var r in rows)
        {
            try { c.Registry.Invoke([r], TweakMode.Apply, c.System.Build); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { c.Log.Write($"Kept by Windows: {r.Path} ({e.Message})"); }
        }
    }
}
