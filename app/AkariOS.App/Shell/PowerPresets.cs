using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.App.Shell;

/// <summary>A preset of Optimize › Power plan: each power setting Choice's value ('Recommended', 'Default' or one of
/// its values), <see cref="All"/> for the ones <see cref="Values"/> doesn't name.</summary>
public sealed record PowerPreset(string Name, string Line, string Icon, string All, IReadOnlyDictionary<string, string> Values);

/// <summary>A Choice of the page as a preset sees it: its values and the one read now (Read false = not read, busy or failed).</summary>
public sealed record PowerChoice(string Id, object? Recommended, object? WindowsDefault, object? Current, bool Read);

/// <summary>A change a preset makes: Revert for the Default, Apply for the rest (Value null = Recommended).</summary>
public sealed record PowerChange(string Id, TweakMode Mode, object? Value);

/// <summary>
/// Optimize › Power plan's presets (ADR 0017's follow-up: build the plan setting by setting, or start from a preset),
/// read from src/UI/PowerPresets.psd1, shared with the PowerShell app (Get-AkariPowerPresetPlan, UI\Catalogue.ps1).
/// </summary>
public static class PowerPresets
{
    public const string File = "src/UI/PowerPresets.psd1";

    private static readonly (string Page, IReadOnlyList<PowerPreset> Presets) Data = Read(new EmbeddedSourceFiles());

    /// <summary>The page they are on: <c>Optimize/Power plan</c>.</summary>
    public static string Page => Data.Page;
    public static IReadOnlyList<PowerPreset> All => Data.Presets;

    public static (string Page, IReadOnlyList<PowerPreset> Presets) Read(ISourceFiles files)
    {
        var h = CatalogData.File(File);
        static string S(DataMap t, string k) => DataValues.Text(t.Get(k)) ?? "";
        var presets = DataValues.AsList(h.Get("Presets")).OfType<DataMap>().Select(p =>
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (p.Get("Values") is DataMap v)
                foreach (var k in v.Keys) values[k] = DataValues.Text(v.Get(k)) ?? "";
            return new PowerPreset(S(p, "Name"), S(p, "Line"), S(p, "Icon"), S(p, "All"), values);
        }).ToList();
        return (S(h, "Page"), presets);
    }

    /// <summary>The value a preset gives a Choice: its own entry, else its All; Recommended / Default = the Choice's.</summary>
    public static object? Value(PowerPreset p, PowerChoice c)
    {
        var v = p.Values.TryGetValue(c.Id, out var own) ? own : p.All;
        return v switch { "Recommended" => c.Recommended, "Default" => c.WindowsDefault, _ => v };
    }

    /// <summary>The changes a preset makes: each Choice not read, or not on its value yet.</summary>
    public static IReadOnlyList<PowerChange> Plan(PowerPreset p, IEnumerable<PowerChoice> choices)
    {
        var plan = new List<PowerChange>();
        foreach (var c in choices)
        {
            var want = Value(p, c);
            if (c.Read && c.Current is not null && RegistryEngine.Matches(c.Current, want)) continue;
            if (RegistryEngine.Matches(want, c.WindowsDefault)) plan.Add(new(c.Id, TweakMode.Revert, null));
            else if (RegistryEngine.Matches(want, c.Recommended)) plan.Add(new(c.Id, TweakMode.Apply, null));
            else plan.Add(new(c.Id, TweakMode.Apply, want));
        }
        return plan;
    }

    /// <summary>The preset every Choice is on now (all read), or "".</summary>
    public static string Active(IReadOnlyList<PowerPreset> presets, IReadOnlyList<PowerChoice> choices)
    {
        if (choices.Count == 0 || choices.Any(c => !c.Read || c.Current is null)) return "";
        return presets.FirstOrDefault(p => Plan(p, choices).Count == 0)?.Name ?? "";
    }
}
