using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.VisualEffects;

/// <summary>src/Tweaks/Optimize/Visual effects/0VisualEffects.ps1 and Files/VisualEffects.ps1: Performance
/// Options' four choices over the effect Toggles in Files/Effects.psd1 (each written and read through its Toggle's
/// own row). Default = every Toggle reverted; Appearance = every effect on; Performance = every effect off;
/// AkariOS = AkariOff's effects off, the rest on. VisualFXSetting is written as the dialog does.</summary>
[TweakCode("performance-visual-effects")]
public sealed class VisualEffects : ITweakCode
{
    private static readonly string[] Modes = ["Default", "AkariOS", "Appearance", "Performance"];
    private const string VisualFxPath = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects";

    private sealed record Effect(string Id, string Off, bool AkariOff, RegistryRow Row);

    private static List<Effect> Load(Tweak tweak, TweakContext c)
    {
        var data = CatalogData.File($"{TweakContext.FolderOf(tweak)}/Files/Effects.psd1")
            ?? throw new InvalidOperationException("Effects.psd1 can't be read");
        var list = new List<Effect>();
        foreach (var h in DataValues.AsList(data.Get("Effects")).OfType<DataMap>())
        {
            var row = CatalogRows.ToRow(h.Get("Row") as DataMap ?? throw new InvalidOperationException("an effect has no Row"))
                ?? throw new InvalidOperationException("an effect's Row has no Path");
            list.Add(new Effect(DataValues.Text(h.Get("Id")) ?? "", DataValues.Text(h.Get("Off")) ?? "", DataValues.Truthy(h.Get("AkariOff")), row));
        }
        return list;
    }

    private static bool IsOffApply(Effect e) => string.Equals(e.Off, "Apply", StringComparison.OrdinalIgnoreCase);

    // Get-VisualEffectsWanted: each effect on (true) or off for a pick; Default = Windows' own
    private static bool Wanted(string mode, Effect e) => mode.ToLowerInvariant() switch
    {
        "default" => IsOffApply(e),
        "appearance" => true,
        "performance" => false,
        "akarios" => !e.AkariOff,
        _ => throw new InvalidOperationException($"Unknown visual effects pick '{mode}'"),
    };

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var effects = Load(tweak, c);
        var on = new bool[effects.Count];
        for (var i = 0; i < effects.Count; i++)
        {
            var e = effects[i];
            var state = c.Registry.State([e.Row], c.System.Build);
            if (state == TweakState.Unknown) throw new InvalidOperationException($"Visual effect {e.Id} could not be read");
            on[i] = IsOffApply(e) ? state != TweakState.Optimized : state == TweakState.Optimized;
        }
        foreach (var mode in Modes)
        {
            var same = true;
            for (var i = 0; i < effects.Count; i++)
                if (on[i] != Wanted(mode, effects[i])) { same = false; break; }
            if (same) return mode;
        }
        return null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => Set(tweak, c, DataValues.Text(value) ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => Set(tweak, c, "Default");

    private static void Set(Tweak tweak, TweakContext c, string mode)
    {
        var pick = mode.ToLowerInvariant();
        if (pick is not ("default" or "akarios" or "appearance" or "performance"))
            throw new InvalidOperationException($"Unknown visual effects pick '{mode}'");
        foreach (var e in Load(tweak, c))
        {
            // Get-VisualEffectsPlan: Default = every Toggle reverted, else the Mode leaving the effect on or off
            var revert = pick == "default" || Wanted(mode, e) == IsOffApply(e);
            c.Registry.Invoke([e.Row], revert ? TweakMode.Revert : TweakMode.Apply, c.System.Build);
        }
        if (pick == "default") c.Registry.RemoveValue(VisualFxPath, "VisualFXSetting");
        else c.Registry.SetValue(VisualFxPath, "VisualFXSetting", pick == "appearance" ? 1 : pick == "performance" ? 2 : 3, "DWord");
    }
}
