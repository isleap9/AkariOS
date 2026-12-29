using System.Globalization;
using System.Text.Json;

namespace AkariOS.Core.Registry;

public enum CoreRegistryHive
{
    HKCU,
    HKLM,
    HKCR,
    HKU,
}

public enum RegistryValueType
{
    /// <summary>A key row (create/delete the key itself); not a value type.</summary>
    Key,
    DWord,
    QWord,
    String,
    ExpandString,
    MultiString,
    Binary,
}

public enum RegistryActionKind
{
    Set,
    Delete,
    CreateKey,
    DeleteKey,
}

/// <summary>One action for a catalog option. <see cref="Value"/> is only present for Set/CreateKey.</summary>
public sealed class RegistryRowAction
{
    public RegistryActionKind Action { get; set; }
    public JsonElement? Value { get; set; }
}

/// <summary>
/// One declarative registry row. A row owns either a key, a whole value, one entry inside a
/// string-like value, or a mask of bits inside a binary value. Multiple rows for one tweak
/// are allowed; conflicting ownership across rows is rejected by validation.
/// </summary>
public sealed class RegistryTargetRow
{
    private Dictionary<string, RegistryRowAction> _values = new(StringComparer.OrdinalIgnoreCase);

    public CoreRegistryHive Hive { get; set; } = CoreRegistryHive.HKCU;

    /// <summary>Registry key path without the hive prefix, e.g. <c>Software\AkariOS\Example</c>.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Value name. Empty string means the key's default value; null only for key rows.</summary>
    public string? Name { get; set; }

    public RegistryValueType Type { get; set; } = RegistryValueType.DWord;

    /// <summary>For string-like values: owns just the <c>name=value;</c> entry with this name.</summary>
    public string? Entry { get; set; }

    /// <summary>For binary values: hex mask of the bits this row owns, e.g. <c>0x0000000F</c>.</summary>
    public string? Mask { get; set; }

    /// <summary>Action per option ID (for toggles: <c>off</c> / <c>on</c>).</summary>
    public Dictionary<string, RegistryRowAction> Values
    {
        get => _values;
        set => _values = value is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : new(value, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsKeyRow => Type == RegistryValueType.Key;
    public bool IsEntryRow => Entry is not null;
    public bool IsMaskRow => Mask is not null;
    public bool IsPartial => IsEntryRow || IsMaskRow;
}

public static class RegistryPath
{
    /// <summary>Normalizes a key path for ownership comparisons.</summary>
    public static string Normalize(string? path)
        => (path ?? string.Empty).Trim().Trim('\\').ToUpperInvariant();

    /// <summary>True when <paramref name="candidate"/> equals <paramref name="ancestor"/> or is beneath it.</summary>
    public static bool IsSameOrDescendant(string candidate, string ancestor)
    {
        var c = Normalize(candidate);
        var a = Normalize(ancestor);
        if (a.Length == 0)
        {
            return c.Length == 0;
        }

        return c.Equals(a, StringComparison.Ordinal) || c.StartsWith(a + "\\", StringComparison.Ordinal);
    }

    public static bool IsStrictDescendant(string candidate, string ancestor)
        => !Normalize(candidate).Equals(Normalize(ancestor), StringComparison.Ordinal)
           && IsSameOrDescendant(candidate, ancestor);
}

public static class RegistryMask
{
    /// <summary>Parses a hex bit mask (optional 0x prefix, up to 64 bits).</summary>
    public static bool TryParse(string? text, out ulong mask)
    {
        mask = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var hex = text.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            hex = hex[2..];
        }

        if (hex.Length is 0 or > 16)
        {
            return false;
        }

        return ulong.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out mask);
    }
}
