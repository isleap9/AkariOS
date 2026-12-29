using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using static AkariOS.Core.Data.DataValues;

namespace AkariOS.Core.Tweaks;

/// <summary>
/// One Entry of a data-list Group: id '&lt;group-id&gt;/&lt;name&gt;', an Action that does the Group's job. Ported
/// from the old Loader, now over the built-in C# rows.
/// </summary>
public static class CatalogEntries
{
    private static bool TryName<T>(string? text, out T value) where T : struct, Enum
    {
        value = default;
        var name = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        return name != null && Enum.TryParse(name, out value);
    }

    /// <summary>The data file row that names an Entry (a row Name may have wildcards; a capability's name before its
    /// version counts too: 'App.StepsRecorder~~~~0.0.1.0' -&gt; row 'App.StepsRecorder').</summary>
    public static DataMap? EntryRow(TweakGroup g, string name)
    {
        var bare = g.EntryKind == EntryKind.CapabilityRemove ? name.Split('~')[0] : name;
        return g.Rows.FirstOrDefault(r => Like(name, Text(r.Get("Name"))) || Like(bare, Text(r.Get("Name"))));
    }

    public static Tweak NewEntry(TweakGroup g, DataMap row)
    {
        var name = Text(row.Get("Name"))!;
        var known = EntryRow(g, name);
        if (known != null && !Truthy(row.Get("Display")))
            foreach (var f in new[] { "Display", "Description", "Risk", "Keep", "StoreId" })
                if (row.Get(f) is null && known.Get(f) is not null) row = row.With(f, known.Get(f));
        var keep = Truthy(row.Get("Keep")) || g.KeepNames.Any(k => Like(name, k));
        var risk = TryName(Text(row.Get("Risk")), out Risk r) ? r : keep ? Risk.Advanced : Risk.Caution;
        return new Tweak
        {
            Id = $"{g.Id}/{name}",
            Name = Truthy(row.Get("Display")) ? Text(row.Get("Display"))! : name,
            Description = Text(row.Get("Description")),
            Section = g.Section,
            Category = g.Category,
            Kind = TweakKind.Action,
            Button = g.EntryKind.Button,
            Reboot = g.EntryKind.Reboot,
            Risk = risk,
            Keep = keep,
            Group = g.Id,
            Package = name,
            EntryKind = g.EntryKind,
            StoreId = Text(row.Get("StoreId")),
            AppType = g.AppType,
            Source = g.Source,
        };
    }

    public static Tweak? ResolveEntry(IEnumerable<TweakGroup> groups, string id)
    {
        var g = groups.FirstOrDefault(x => id.StartsWith(x.Id + "/", StringComparison.Ordinal));
        if (g is null || id.Length <= g.Id.Length + 1) return null;
        return NewEntry(g, DataMap.Of(("Name", id[(g.Id.Length + 1)..])));
    }
}

/// <summary>Turns a built-in Registry row map into a <see cref="RegistryRow"/> (the old Loader.ToRow, pure).</summary>
public static class CatalogRows
{
    public static RegistryRow? ToRow(DataMap e)
    {
        if (e.Get("Path") is not string p) return null;
        var keyRow = !e.ContainsKey("Name");
        return new RegistryRow(p, keyRow ? null : DataValues.Text(e.Get("Name")), DataValues.Text(e.Get("Type")), e.Get("Value"), ToOsValue(e.Get("Default")), keyRow)
        {
            Entry = e.ContainsKey("Entry") ? DataValues.Text(e.Get("Entry")) : null,
            Mask = e.ContainsKey("Mask") ? e.Get("Mask") : null,
        };
    }

    public static OsValue ToOsValue(object? v) =>
        v is DataMap h && (h.ContainsKey("Win10") || h.ContainsKey("Win11")) ? new OsValue(h.Get("Win10"), h.Get("Win11")) : OsValue.Both(v);
}
