using System.Globalization;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;

namespace AkariOS.Core.Tweaks;

/// <summary>One value a Tweak changes, as text: now, when applied (a Choice: Recommended), Windows' default, and before
/// AkariOS first changed it (null: not saved).</summary>
public sealed record DetailRow(string Name, string Path, string Now, string Applied, string Default, string? Before)
{
    public bool HasBefore => Before is not null;
}

/// <summary>
/// "What it changes" (native only, after Akari Dash's preview): every value of a Tweak's rows. Note: what the list can't
/// say (code the Tweak runs), or "". UndoWhen: when the values Undo would put back were saved (local time), null when there
/// is nothing to undo.
/// </summary>
public sealed record TweakDetails(string Id, string Name, bool IsChoice, IReadOnlyList<DetailRow> Rows, string Note, DateTime? UndoWhen)
{
    public const string AllCode = "This tweak runs its own steps, so its changes can't be listed one by one.";
    public const string SomeCode = "It also runs a step of its own that isn't listed here.";
    public const string CantRead = "Its values can't be read on this PC.";

    public bool CanUndo => UndoWhen is not null;

    /// <summary>Reads them; nothing is written.</summary>
    public static TweakDetails Read(Tweak t, TweakContext c, object? choiceDefault, OriginalsStore? originals)
    {
        var rows = t.Registry;
        var note = t.Has("After") ? SomeCode : "";
        if (t.RowsAreCode)
        {
            try { rows = t.Code?.Rows(t, c); } catch (Exception) { rows = null; }
        }
        // a Choice over many settings, a script-block Toggle
        if (t.Has("Value") || rows is not { Count: > 0 }) return new(t.Id, t.Name, t.Kind == TweakKind.Choice, [], AllCode, null);

        var saved = originals?.Get(t.Id);
        try
        {
            var list = rows.Select(r =>
            {
                var place = r.IsKeyRow ? null : RunHistory.ReadRow(c.Registry, r);
                var before = place is null ? null : saved?.Rows.FirstOrDefault(x => OriginalsStore.SamePlace(x, place));
                var applied = t.Kind == TweakKind.Choice ? t.Recommended : r.Value;
                var fallback = t.Kind == TweakKind.Choice ? choiceDefault : r.Default.For(c.System.Build);
                // a row owning part of a value: its entry's text, or only its bits
                var part = RegistryParts.IsPart(r);
                object? Part(object? v) => part ? RegistryParts.Expected(r, v) : v;
                var now = r.IsKeyRow ? (c.Registry.KeyExists(r.Path) ? "Key" : null) : part ? c.Registry.Current(r) : c.Registry.GetRaw(r.Path, r.Name!)?.Data;
                var name = r.IsKeyRow ? $"{r.Path[(r.Path.LastIndexOf('\\') + 1)..]} (key)" : r.Entry is not null ? $"{r.Name} \u203A {r.Entry}" : r.Name!;
                return new DetailRow(name, r.Path,
                    Show(now, r), Show(Part(applied), r), Show(Part(fallback), r), before is null ? null : before.Exists ? Show(Part(before.Data), r) : "Not set");
            }).ToList();
            DateTime? when = saved is not null && originals!.Differs(saved)
                ? DateTime.TryParse(saved.When, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var w) ? w : DateTime.MinValue
                : null;
            return new(t.Id, t.Name, t.Kind == TweakKind.Choice, list, note, when);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException)
        {
            return new(t.Id, t.Name, t.Kind == TweakKind.Choice, [], CantRead, null);
        }
    }

    private static string Show(object? v, RegistryRow r) => r.IsKeyRow ? (v is null ? "No key" : "Key") : Text(v, r.Type);

    /// <summary>A value as people read it: numbers with their hex when large, bytes as hex (the first 16).</summary>
    public static string Text(object? v, string? type)
    {
        switch (v)
        {
            case null: return "Not set";
            case byte[] b:
                return b.Length == 0 ? "(empty)" : string.Join(' ', b.Take(16).Select(x => x.ToString("x2", CultureInfo.InvariantCulture))) + (b.Length > 16 ? $" … ({b.Length} bytes)" : "");
            case string s when string.Equals(type, "Binary", StringComparison.OrdinalIgnoreCase) && s.Contains(','):
                return Text(RegistryEngine.Convert(s, Microsoft.Win32.RegistryValueKind.Binary, "") as byte[], type);
            case string s: return s.Length == 0 ? "(empty)" : s;
            case System.Collections.IEnumerable list when v is not string: return string.Join(", ", list.Cast<object?>());
            case int i when i < 0: return Number(unchecked((uint)i));
            case int or uint or long or ulong: return Number(System.Convert.ToDecimal(v, CultureInfo.InvariantCulture) is var d and >= 0 ? (ulong)d : 0);
            default: return System.Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        }
    }

    private static string Number(ulong n) => n < 1000 ? n.ToString(CultureInfo.InvariantCulture) : $"{n.ToString(CultureInfo.InvariantCulture)} (0x{n:X})";
}
