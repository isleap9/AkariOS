using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;

namespace AkariOS.Core.Tweaks;

/// <summary>What a Tweak's values were just before AkariOS first changed them.</summary>
public sealed record Original(string When, IReadOnlyList<UndoRow> Rows);

/// <summary>
/// originals.json (native only, after Akari Dash's Original Values): <c>{ "id": { "When", "Rows" } }</c>. Kept by the
/// Runner the first time a Tweak is Applied or Reverted (only one whose rows are all it changes:
/// <see cref="RunHistory.Undoable"/>), never overwritten by later changes, and gone once undone. Undo writes exactly these
/// values back, where a Revert writes Windows' default.
/// </summary>
public sealed class OriginalsStore(string path, RegistryEngine registry)
{
    public string Path { get; } = path;

    /// <summary>The Tweak's saved values, or null.</summary>
    public Original? Get(string id)
    {
        try { return All().GetValueOrDefault(id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The Tweak's rows as they are now, before a change; null for one Undo can't put back.</summary>
    public IReadOnlyList<UndoRow>? Capture(Tweak t)
    {
        if (!RunHistory.Undoable(t)) return null;
        var rows = t.Registry!.Select(r => RunHistory.ReadRow(registry, r)).ToList();
        // a kind Undo can't write back exactly (REG_NONE bytes)
        return rows.Any(r => r.Data is byte[]) ? null : rows;
    }

    /// <summary>The change went through: the rows it had before are kept, unless saved by an earlier change (a row the
    /// Tweak has gained since is added).</summary>
    public void Keep(string id, IReadOnlyList<UndoRow> before, DateTime now)
    {
        var all = All();
        var old = all.GetValueOrDefault(id);
        var add = before.Where(b => old is null || !old.Rows.Any(r => SamePlace(r, b))).ToList();
        if (add.Count == 0) return;
        all[id] = old is null ? new Original(now.ToString("o", CultureInfo.InvariantCulture), add) : old with { Rows = [.. old.Rows, .. add] };
        Save(all);
    }

    public void Remove(string id)
    {
        var all = All();
        if (all.Remove(id)) Save(all);
    }

    /// <summary>Whether any saved value differs from what the PC has now.</summary>
    public bool Differs(Original o) => o.Rows.Any(r => !SameValue(r, RunHistory.ReadRow(registry, r.Path, r.Name, r.Entry, r.Mask)));

    /// <summary>Undo: the saved values written back as one unit, then forgotten.</summary>
    public void Undo(string id)
    {
        var o = Get(id) ?? throw new InvalidOperationException("its earlier values aren't saved any more");
        registry.Whole(remember =>
        {
            foreach (var r in o.Rows)
            {
                remember(r.Path, r.Name);
                RunHistory.RestoreRow(registry, r);
            }
        });
        Remove(id);
    }

    public static bool SamePlace(UndoRow a, UndoRow b) =>
        string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase) && string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Entry, b.Entry, StringComparison.OrdinalIgnoreCase) && string.Equals(a.Mask, b.Mask, StringComparison.OrdinalIgnoreCase);

    // a Mask row: only its bits count
    private static bool SameValue(UndoRow a, UndoRow b) => a.Exists == b.Exists && (!a.Exists || (a.Kind == b.Kind && (a.Mask is null
        ? Text(a.Data) == Text(b.Data)
        : string.Join(",", RegistryParts.Masked(a.Data, a.Mask)!) == string.Join(",", RegistryParts.Masked(b.Data, a.Mask)!))));

    private static string Text(object? data) => data is string[] list ? string.Join('\0', list) : System.Convert.ToString(data, CultureInfo.InvariantCulture) ?? "";

    // a file that can't be parsed is set aside, never overwritten: it may hold the only copy of the user's values
    private Dictionary<string, Original> All()
    {
        var all = new Dictionary<string, Original>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(Path)) return all;
        try
        {
            if (JsonNode.Parse(File.ReadAllText(Path)) is not JsonObject root) throw new JsonException("not an object");
            foreach (var (id, node) in root)
                if (node is JsonObject o && o["Rows"] is JsonArray rows)
                    all[id] = new Original(o["When"]?.GetValue<string>() ?? "", [.. rows.OfType<JsonObject>().Select(RowOf)]);
            return all;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            File.Move(Path, Path + ".bad", overwrite: true);
            return new Dictionary<string, Original>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static UndoRow RowOf(JsonObject o) => new(o["Path"]?.GetValue<string>() ?? "", o["Name"]?.GetValue<string>() ?? "",
        o["Exists"]?.GetValue<bool>() ?? false, o["Kind"]?.GetValue<string>() ?? "",
        o["Data"] is { } d ? RunHistory.DataOf(JsonSerializer.SerializeToElement(d)) : null)
    {
        Entry = o["Entry"]?.GetValue<string>(),
        Mask = o["Mask"]?.GetValue<string>(),
    };

    // written beside and moved over, so a crash halfway never loses the file
    private void Save(Dictionary<string, Original> all)
    {
        var root = new JsonObject();
        foreach (var (id, o) in all.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            root[id] = new JsonObject
            {
                ["When"] = o.When,
                ["Rows"] = new JsonArray([.. o.Rows.Select(x => new JsonObject
                {
                    ["Path"] = x.Path, ["Name"] = x.Name, ["Exists"] = x.Exists, ["Kind"] = x.Kind,
                    ["Data"] = x.Data is null ? null : JsonSerializer.SerializeToNode(x.Data, x.Data.GetType()),
                }.WithParts(x))]),
            };
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path + ".tmp", root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(Path + ".tmp", Path, overwrite: true);
    }
}
