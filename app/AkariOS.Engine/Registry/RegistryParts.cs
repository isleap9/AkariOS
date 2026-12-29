using System.Globalization;
using AkariOS.Core.Data;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Registry;

/// <summary>
/// Rows that own part of a value (src/Core/Registry.ps1's part rows, plan docs/plans/2026-12-02-registry-parts.md), pure.
/// Entry: one <c>name=value;</c> entry of a String (DirectXUserGlobalSettings, after Akari Dash's RegistryEntryLocation);
/// Value / Default = the entry's text, null = the entry removed (the value too when no entry is left). Mask: some bits of
/// a Binary (UserPreferencesMask); Value as long as the mask, Default at least as long (the whole value a write starts from).
/// </summary>
public static class RegistryParts
{
    /// <summary>Test-AkariPartRow.</summary>
    public static bool IsPart(RegistryRow r) => r.Entry is not null || r.Mask is not null;

    /// <summary>ConvertTo-AkariBytes: hex text ('0e,0c') or bytes / numbers as bytes; null stays null.</summary>
    public static byte[]? Bytes(object? data) => data switch
    {
        null => null,
        byte[] b => b,
        string hex => hex.Split(',').Where(h => h.Trim().Length > 0)
            .Select(h => byte.Parse(h.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray(),
        object?[] a => a.Select(x => System.Convert.ToByte(x, CultureInfo.InvariantCulture)).ToArray(),
        _ => [System.Convert.ToByte(data, CultureInfo.InvariantCulture)],
    };

    /// <summary>ConvertFrom-AkariEntryText: the entries in order, parts trimmed ('a' alone = Value '').</summary>
    public static IReadOnlyList<(string Name, string Value)> Entries(string? text) =>
        (text ?? "").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0)
            .Select(p => p.Split('=', 2))
            .Select(nv => (nv[0].Trim(), nv.Length == 2 ? nv[1].Trim() : ""))
            .ToList();

    /// <summary>Get-AkariEntryValue: the entry's text, or null (names without case).</summary>
    public static string? EntryValue(string? text, string entry) =>
        Entries(text).Where(p => string.Equals(p.Name, entry, StringComparison.OrdinalIgnoreCase)).Select(p => p.Value).FirstOrDefault();

    /// <summary>
    /// Set-AkariEntryValue: the text with the entry set to <paramref name="value"/> (null = removed), the others kept in
    /// order, a new one last; null when no entry is left.
    /// </summary>
    public static string? SetEntry(string? text, string entry, object? value)
    {
        var pairs = Entries(text).ToList();
        var i = pairs.FindIndex(p => string.Equals(p.Name, entry, StringComparison.OrdinalIgnoreCase));
        if (value is null) { if (i >= 0) pairs.RemoveAt(i); }
        else if (i >= 0) pairs[i] = (pairs[i].Name, DataValues.Text(value) ?? "");
        else pairs.Add((entry, DataValues.Text(value) ?? ""));
        return pairs.Count == 0 ? null : string.Concat(pairs.Select(p => $"{p.Name}={p.Value};"));
    }

    /// <summary>Get-AkariMaskedBytes: the bytes AND the mask, as long as the mask (missing bytes read 0).</summary>
    public static byte[]? Masked(object? bytes, object mask)
    {
        var b = Bytes(bytes);
        var m = Bytes(mask)!;
        return b is null ? null : m.Select((x, i) => (byte)((i < b.Length ? b[i] : 0) & x)).ToArray();
    }

    /// <summary>Merge-AkariMaskBytes: the current bytes with the mask's bits from the value, as long as the longer.</summary>
    public static byte[] Merge(object? current, object? value, object mask)
    {
        var c = Bytes(current) ?? [];
        var v = Bytes(value) ?? [];
        var m = Bytes(mask)!;
        static byte At(byte[] a, int i) => i < a.Length ? a[i] : (byte)0;
        return Enumerable.Range(0, Math.Max(c.Length, m.Length))
            .Select(i => (byte)((At(c, i) & ~At(m, i)) | (At(v, i) & At(m, i)))).ToArray();
    }

    /// <summary>Get-AkariRowExpected's part: what a part row reads when it holds <paramref name="v"/>.</summary>
    public static object? Expected(RegistryRow r, object? v) =>
        v is null ? null : r.Mask is not null ? Masked(v, r.Mask) : DataValues.Text(v);

    /// <summary>A part row's reading of the whole value it is part of (Get-AkariRowValue's part).</summary>
    public static object? Read(RegistryRow r, object? whole) =>
        r.Entry is not null ? EntryValue(whole as string ?? "", r.Entry)
        : whole is byte[] b ? Masked(b, r.Mask!) : null;

    /// <summary>
    /// Resolve-AkariPartValue: the whole value with the part set to <paramref name="v"/>: the String with the entry set
    /// (null: no entry left), or the Binary with the mask's bits from v (a missing value starts from Default, which also
    /// replaces a value that isn't Binary or is shorter than it: UserPreferencesMask written as hex(2) or cut short).
    /// </summary>
    public static object? Resolve(RegistryRow r, object? whole, object? v, int build)
    {
        if (r.Entry is not null) return SetEntry(whole as string ?? "", r.Entry, v);
        var def = Bytes(r.Default.For(build)) ?? [];
        return Merge(whole is byte[] b && b.Length >= def.Length ? b : def, v, r.Mask!);
    }
}
