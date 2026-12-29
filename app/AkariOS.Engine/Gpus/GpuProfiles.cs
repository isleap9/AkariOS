using System.Text.Json;
using System.Text.Json.Nodes;

namespace AkariOS.Core.Gpus;

/// <summary>Settings saved under a name for one card (its PCI instance id).</summary>
public sealed record GpuProfile(string Name, string Card, GpuTuning Settings);

/// <summary>An NVIDIA card the driver and Windows agree on: the same PCI bus, one card on it.</summary>
public static class GpuPairs
{
    /// <summary>Each card with its NVML card, or null (other makers, no bus, two on one bus number).</summary>
    public static IReadOnlyList<(GpuCard Card, INvmlCard? Nvml)> Match(IReadOnlyList<GpuCard> cards, IReadOnlyList<INvmlCard> nvml) =>
    [
        .. cards.Select(c =>
        {
            var same = c.Vendor == GpuVendor.Nvidia && c.Bus is { } bus ? nvml.Where(n => n.Bus == bus).ToList() : [];
            var one = same.Count == 1 && cards.Count(x => x.Vendor == GpuVendor.Nvidia && x.Bus == c.Bus) == 1;
            return (c, one ? same[0] : null);
        }),
    ];
}

/// <summary>
/// gpu-profiles.json (native only): the saved profiles, which one each card gets at sign-in, and why sign-in was turned
/// off by itself (the PC stopped soon after the settings were set). Only settings in force can be saved: ones the page
/// tried and kept, or the driver's own.
/// </summary>
public sealed class GpuProfileStore(string path)
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public string Path => path;

    public List<GpuProfile> Profiles { get; } = [];

    /// <summary>Card (PCI instance id) → the profile's name it gets at sign-in.</summary>
    public Dictionary<string, string> SignIn { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Why sign-in was turned off by itself, or "".</summary>
    public string TurnedOff { get; set; } = "";

    /// <summary>Card (PCI instance id) → its fan curve's points (GpuFanCurve), run now and at every sign-in.</summary>
    public Dictionary<string, string> Curves { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The sign-in task is needed: a sign-in profile or a fan curve.</summary>
    public bool NeedsSignIn => AtSignIn().Count > 0 || Curves.Count > 0;

    /// <summary>The card's fan curve; null = none (the fans are the driver's again).</summary>
    public void SetCurve(string card, GpuFanCurve? curve)
    {
        if (curve is null) Curves.Remove(card);
        else if (curve.Valid) Curves[card] = curve.Points;
        else throw new ArgumentException($"Not a fan curve: {curve.Points}.");
        Write();
    }

    public IEnumerable<GpuProfile> Of(string card) => Profiles.Where(p => string.Equals(p.Card, card, StringComparison.OrdinalIgnoreCase));

    public GpuProfile? Find(string card, string name) => Of(card).FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The profile each card gets at sign-in (ones whose profile is gone are left out).</summary>
    public IReadOnlyList<GpuProfile> AtSignIn() => [.. SignIn.Select(s => Find(s.Key, s.Value)).OfType<GpuProfile>()];

    /// <summary>Saves (or replaces) a profile; a name is trimmed and can't be empty.</summary>
    public GpuProfile Save(string card, string name, GpuTuning settings)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ArgumentException("Give the profile a name.");
        if (Find(card, name) is { } old) Profiles.Remove(old);
        var p = new GpuProfile(name, card, settings);
        Profiles.Add(p);
        Write();
        return p;
    }

    /// <summary>Deletes a profile, and its card's sign-in when it was that one.</summary>
    public void Delete(string card, string name)
    {
        Profiles.RemoveAll(p => string.Equals(p.Card, card, StringComparison.OrdinalIgnoreCase) && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (SignIn.TryGetValue(card, out var s) && string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) SignIn.Remove(card);
        Write();
    }

    /// <summary>The card's sign-in profile; null = nothing at sign-in.</summary>
    public void SetSignIn(string card, string? name)
    {
        if (name is null) SignIn.Remove(card);
        else if (Find(card, name) is { } p)
        {
            SignIn[card] = p.Name;
            TurnedOff = "";
        }
        else throw new ArgumentException($"No profile named {name}.");
        Write();
    }

    /// <summary>Every card's sign-in off and every fan curve, saying why.</summary>
    public void TurnOff(string why)
    {
        SignIn.Clear();
        Curves.Clear();
        TurnedOff = why;
        Write();
    }

    /// <summary>Reads the file; a missing or broken one = nothing saved.</summary>
    public GpuProfileStore Load()
    {
        Profiles.Clear();
        SignIn.Clear();
        Curves.Clear();
        TurnedOff = "";
        if (!File.Exists(path)) return this;
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path)) is not JsonObject o) return this;
            foreach (var n in o["Profiles"] as JsonArray ?? [])
                if (n is JsonObject p && (string?)p["Name"] is { Length: > 0 } name && (string?)p["Card"] is { Length: > 0 } card)
                    Profiles.Add(new(name, card, new((int?)p["Power"], (int?)p["MaxClock"], (int?)p["Core"], (int?)p["Memory"]) { Fan = (int?)p["Fan"] }));
            if (o["SignIn"] is JsonObject s)
                foreach (var (card, name) in s)
                    if ((string?)name is { Length: > 0 } n) SignIn[card] = n;
            TurnedOff = (string?)o["TurnedOff"] ?? "";
            if (o["Curves"] is JsonObject c)
                foreach (var (card, points) in c)
                    if ((string?)points is { Length: > 0 } p && new GpuFanCurve(p).Valid) Curves[card] = p;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { }
        return this;
    }

    private void Write()
    {
        var o = new JsonObject
        {
            ["Profiles"] = new JsonArray([.. Profiles.Select(p => (JsonNode)new JsonObject
            {
                ["Name"] = p.Name, ["Card"] = p.Card, ["Power"] = p.Settings.Power, ["MaxClock"] = p.Settings.MaxClock,
                ["Core"] = p.Settings.Core, ["Memory"] = p.Settings.Memory, ["Fan"] = p.Settings.Fan,
            })]),
            ["SignIn"] = new JsonObject(SignIn.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value))),
            ["TurnedOff"] = TurnedOff,
            ["Curves"] = new JsonObject(Curves.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value))),
        };
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, o.ToJsonString(Indented));
    }
}

/// <summary>
/// Settings at sign-in (AkariOS-Native.exe --gpu-sign-in, a scheduled task at the user's sign-in, run with the highest
/// privileges): each card's sign-in profile set and read back. A marker file is on disk from before the first setting
/// until <see cref="Settle"/> later: still there at the next sign-in, the PC stopped soon after the settings were set,
/// so nothing is set and sign-in is turned off.
/// </summary>
public sealed class GpuSignIn(GpuProfileStore store, GpuTryMarker marker, IAkariLog log)
{
    public const string TaskPath = @"\AkariOS\";
    public const string TaskName = "Graphics card settings";
    public const string Argument = "--gpu-sign-in";
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(60);

    public const string StoppedText = "The PC stopped within a minute after the sign-in settings were set, so AkariOS turned them off. Try lower settings first.";

    /// <summary>Sets them: the cards' settings that were set, by name. Never throws.</summary>
    public IReadOnlyList<string> Apply(Func<IReadOnlyList<GpuCard>> cards, Func<IReadOnlyList<INvmlCard>> nvml)
    {
        store.Load();
        if (marker.Left)
        {
            log.Write($"Warning: graphics card settings at sign-in: {StoppedText}");
            store.TurnOff(StoppedText);
            marker.End();
            return [];
        }
        var wanted = store.AtSignIn();
        if (wanted.Count == 0) return [];
        var set = new List<string>();
        try
        {
            var pairs = GpuPairs.Match(cards(), nvml());
            marker.Begin(string.Join("; ", wanted.Select(w => $"{w.Card}: {w.Name}")));
            foreach (var w in wanted)
            {
                var (card, n) = pairs.FirstOrDefault(p => string.Equals(p.Card.InstanceId, w.Card, StringComparison.OrdinalIgnoreCase));
                if (n is null)
                {
                    log.Write($"Skipped: graphics card settings at sign-in: {w.Name}: the card isn't there or the NVIDIA driver doesn't know it");
                    continue;
                }
                try
                {
                    var tuner = new GpuTuner(n);
                    tuner.SetChecked(w.Settings);
                    log.Write($"Applied: {card.Name}: {w.Name} at sign-in ({w.Settings.Text(tuner.Limits.Defaults)})");
                    set.Add(card.Name);
                }
                catch (Exception e) when (e is InvalidOperationException or ArgumentException)
                {
                    log.Write($"Failed: {card.Name}: {w.Name} at sign-in: {e.Message}");
                }
            }
        }
        catch (Exception e)
        {
            log.Write($"Failed: graphics card settings at sign-in: {e.Message}");
        }
        if (set.Count == 0) marker.End();
        return set;
    }

    /// <summary>After <see cref="Settle"/> with the PC still up: the marker goes.</summary>
    public void Settled() => marker.End();
}
