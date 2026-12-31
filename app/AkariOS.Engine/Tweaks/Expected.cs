using System.Globalization;
using System.Text.Json;

namespace AkariOS.Core.Tweaks;

/// <summary>What a setting should be: the last Mode asked for, a Choice's value (null = its Recommended), when.</summary>
public sealed record Expected(TweakMode Mode, object? Value, string When);

/// <summary>
/// expected.json (src/Core/State.ps1's Get- / Set-AkariExpected): <c>{ "id": { "Mode": "Apply" | "Revert", "Value": …,
/// "When": "…" } }</c>, the latest change per Toggle or Choice (no Group Entries), written by the Runner on Applied,
/// Reverted and Already. The PowerShell app's file has the same shape.
/// </summary>
public sealed class ExpectedStore(string path)
{
    public string Path { get; } = path;

    public Dictionary<string, Expected> All()
    {
        var s = new Dictionary<string, Expected>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path));
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object || !p.Value.TryGetProperty("Mode", out var m)) continue;
                if (!Enum.TryParse<TweakMode>(m.GetString(), out var mode)) continue;
                var value = p.Value.TryGetProperty("Value", out var v) ? ValueOf(v) : null;
                var when = p.Value.TryGetProperty("When", out var w) && w.ValueKind == JsonValueKind.String ? w.GetString() ?? "" : "";
                s[p.Name] = new Expected(mode, value, when);
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException) { }
        return s;
    }

    private static object? ValueOf(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Number when v.TryGetInt32(out var i) => i,
        JsonValueKind.Number when v.TryGetInt64(out var l) => l,
        JsonValueKind.Number => v.GetDouble(),
        JsonValueKind.String => v.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    /// <summary>Remove-AkariExpected: Undo put the user's own value back.</summary>
    public void Remove(string id)
    {
        var s = All();
        if (!s.Remove(id)) return;
        var o = s.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(p => p.Key, p => new Dictionary<string, object?> { ["Mode"] = p.Value.Mode.ToString(), ["Value"] = p.Value.Value, ["When"] = p.Value.When });
        File.WriteAllText(Path, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Set-AkariExpected: Toggles and Choices only (not Group Entries); Value kept for a Choice's Apply.</summary>
    public void Set(Tweak t, TweakMode mode, object? value, DateTime now)
    {
        if (t.Kind is not (TweakKind.Toggle or TweakKind.Choice) || t.EntryKind is not null) return;
        var s = All();
        s[t.Id] = new Expected(mode, mode == TweakMode.Apply && t.Kind == TweakKind.Choice ? value : null, now.ToString("o", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var o = s.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(p => p.Key, p => new Dictionary<string, object?> { ["Mode"] = p.Value.Mode.ToString(), ["Value"] = p.Value.Value, ["When"] = p.Value.When });
        File.WriteAllText(Path, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true }));
    }
}
