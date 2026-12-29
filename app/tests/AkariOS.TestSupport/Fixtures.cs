using AkariOS.Core.Data;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>Direct C# builders for fixture Tweaks (no PowerShell parsing).</summary>
public static class FixtureTweaks
{
    public static RegistryRow ValueRow(string path, string name, string type, object? value, object? def = null, string? entry = null, object? mask = null) =>
        new(path, name, type, value, ToOs(def), false) { Entry = entry, Mask = mask };

    public static RegistryRow KeyRow(string path, string? value, string? def = null) =>
        new(path, null, null, value, ToOs(def), true);

    private static OsValue ToOs(object? v) => v is OsValue ov ? ov : OsValue.Both(v);

    public static ChoiceValue Choice(object? value, string label, Risk? risk = null) => new(value, label, risk);

    public static Tweak Create(
        string id,
        string? name = null,
        TweakKind kind = TweakKind.Toggle,
        string section = "Optimize",
        string category = "Gaming",
        Risk risk = Risk.Safe,
        string? description = "x",
        string? source = null,
        IReadOnlyList<RegistryRow>? registry = null,
        bool rowsAreCode = false,
        IReadOnlyList<ChoiceValue>? choices = null,
        object? recommended = null,
        object? @default = null,
        IReadOnlyList<string>? requires = null,
        IReadOnlyList<string>? winget = null,
        string? wingetSource = null,
        string? appType = null,
        string? storeId = null,
        string? removeWith = null,
        string? group = null,
        string? package = null,
        EntryKind? entryKind = null,
        bool keep = false,
        IReadOnlyList<string>? blocks = null,
        bool? needsCode = null,
        bool safeMode = false,
        bool restarts = false,
        bool restartsRevert = false,
        bool explorer = false,
        bool akariOS = false,
        bool guided = true,
        bool edit = false,
        bool reboot = false,
        string button = "Run",
        string? confirm = null,
        ITweakCode? code = null)
    {
        var names = blocks ?? [];
        return new Tweak
        {
            Id = id,
            Name = name ?? id,
            Description = description,
            Section = section,
            Category = category,
            Kind = kind,
            Risk = risk,
            Button = button,
            Confirm = confirm,
            Reboot = reboot,
            SafeMode = safeMode,
            Restarts = restarts,
            RestartsRevert = restartsRevert,
            Explorer = explorer,
            AkariOS = akariOS,
            Guided = guided,
            Editable = edit,
            Requires = requires ?? [],
            Registry = registry,
            RowsAreCode = rowsAreCode,
            Choices = choices ?? [],
            Recommended = recommended,
            Default = @default,
            Winget = winget ?? [],
            WingetSource = wingetSource,
            AppType = appType,
            StoreId = storeId,
            RemoveWith = removeWith,
            Group = group,
            Package = package,
            EntryKind = entryKind,
            Keep = keep,
            Blocks = names.ToHashSet(StringComparer.Ordinal),
            NeedsCode = needsCode ?? (names.Count > 0 || rowsAreCode || code is not null),
            Code = code,
            Source = source ?? $"src/Tweaks/{section}/{category}/{id}.ps1",
        };
    }

    public static TweakGroup Group(string id, EntryKind kind, params DataMap[] rows) => new()
    {
        Id = id,
        Name = id,
        Section = "Apps",
        Category = kind.Button == "Install" ? "Install" : "Remove",
        EntryKind = kind,
        Source = "x",
        Rows = rows,
    };

    public static LoadResult Load(IReadOnlyList<Tweak> tweaks, IReadOnlyList<TweakGroup>? groups = null, IReadOnlyList<Problem>? problems = null) =>
        new(tweaks, groups ?? [], problems ?? []);
}

/// <summary>A mutable fixture catalog for tests that add Tweaks one by one.</summary>
public sealed class FixtureCatalog
{
    public List<Tweak> Tweaks { get; } = [];
    public List<TweakGroup> Groups { get; } = [];
    public List<Problem> Problems { get; } = [];

    public FixtureCatalog Add(Tweak tweak) { Tweaks.Add(tweak); return this; }
    public FixtureCatalog Add(TweakGroup group) { Groups.Add(group); return this; }
    public LoadResult Load() => new(Tweaks, Groups, Problems);
}

/// <summary>Fixture src/ files plus the fixture Tweaks they describe, with no PowerShell parsing.</summary>
public sealed class FixtureFiles : ISourceFiles
{
    private readonly MemorySourceFiles _files = new();
    private readonly FixtureCatalog _catalog = new();

    public FixtureFiles Add(string path, string text) { _files.Add(path, text); return this; }
    public FixtureFiles AddTweak(Tweak tweak) { _catalog.Add(tweak); return this; }
    public FixtureFiles AddTweaks(params Tweak[] tweaks) { foreach (var t in tweaks) _catalog.Add(t); return this; }
    public FixtureFiles AddGroup(TweakGroup group) { _catalog.Add(group); return this; }
    public FixtureFiles AddProblem(Problem problem) { _catalog.Problems.Add(problem); return this; }
    public LoadResult Load() => _catalog.Load();

    public IReadOnlyList<string> List(string prefix) => _files.List(prefix);
    public bool Exists(string path) => _files.Exists(path);
    public byte[] ReadBytes(string path) => _files.ReadBytes(path);
}
