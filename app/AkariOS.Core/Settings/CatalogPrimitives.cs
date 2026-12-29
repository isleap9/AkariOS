namespace AkariOS.Core.Settings;

/// <summary>A Windows build with its update-build revision (UBR).</summary>
public readonly record struct WinBuild(int Build, int Revision = 0) : IComparable<WinBuild>
{
    public int CompareTo(WinBuild other)
        => Build != other.Build ? Build.CompareTo(other.Build) : Revision.CompareTo(other.Revision);

    public static bool operator <(WinBuild left, WinBuild right) => left.CompareTo(right) < 0;
    public static bool operator >(WinBuild left, WinBuild right) => left.CompareTo(right) > 0;
    public static bool operator <=(WinBuild left, WinBuild right) => left.CompareTo(right) <= 0;
    public static bool operator >=(WinBuild left, WinBuild right) => left.CompareTo(right) >= 0;
}

/// <summary>Inclusive Windows build range; an empty range list means "every build".</summary>
public sealed record BuildRange(WinBuild Min, WinBuild Max)
{
    public bool Contains(WinBuild build) => build >= Min && build <= Max;

    public static BuildRange AtLeast(int minBuild)
        => new(new WinBuild(minBuild), new WinBuild(int.MaxValue, int.MaxValue));

    public static BuildRange AtMost(int maxBuild)
        => new(new WinBuild(0), new WinBuild(maxBuild, int.MaxValue));

    public static BuildRange Between(int minBuild, int maxBuild)
        => new(new WinBuild(minBuild), new WinBuild(maxBuild, int.MaxValue));

    public static BuildRange Windows10 { get; } = new(new WinBuild(0), new WinBuild(21999, int.MaxValue));

    public static BuildRange Windows11 { get; } = new(new WinBuild(22000), new WinBuild(int.MaxValue, int.MaxValue));

    public bool IsValid => Min <= Max;
}

public sealed record WindowsRelease(string Name, int Build);

public static class WindowsReleases
{
    /// <summary>Known Windows releases, newest first.</summary>
    public static IReadOnlyList<WindowsRelease> All { get; } =
    [
        new("Windows 11 26H2", 26300),
        new("Windows 11 25H2", 26200),
        new("Windows 11 24H2", 26100),
        new("Windows 11 23H2", 22631),
        new("Windows 10 22H2", 19045),
    ];

    public static WindowsRelease Latest => All[0];

    public static WindowsRelease? ForBuild(int build) => All.FirstOrDefault(r => r.Build == build);
}

public enum HardwareRequirement
{
    Battery,
    HybridSleepCapable,
}

/// <summary>Build and hardware conditions under which a setting or target is live.</summary>
public sealed record Availability
{
    public IReadOnlyList<BuildRange> Builds { get; init; } = [];

    public IReadOnlyList<HardwareRequirement> Hardware { get; init; } = [];

    /// <summary>Presentation gate only; detection is unaffected.</summary>
    public bool RequiresAdvancedUnlock { get; init; }

    /// <summary>Only meaningful for powercfg settings whose setting GUID may not exist on this PC.</summary>
    public bool ValidatesExistence { get; init; }

    public static Availability Everywhere { get; } = new();

    public bool Allows(WinBuild build) => Builds.Count == 0 || Builds.Any(range => range.Contains(build));
}

public enum PowerContext
{
    Always,
    AC,
    DC,
}

public enum RoleKind
{
    WindowsDefault,
    Recommended,
}

/// <summary>A state's role, optionally restricted to specific Windows builds.</summary>
public sealed record StateRole(RoleKind Kind, PowerContext Context = PowerContext.Always)
{
    /// <summary>Empty means the role applies on every build.</summary>
    public IReadOnlyList<BuildRange> AppliesTo { get; init; } = [];

    public static StateRole Recommended { get; } = new(RoleKind.Recommended);

    public static StateRole WindowsDefault { get; } = new(RoleKind.WindowsDefault);
}

public enum ControlKind
{
    Toggle,
    CheckBox,
    TextBox,
    List,
    Selection,
    Slider,
    Action,
    KeyedSelection,
    CheckList,
}

public enum RiskLevel
{
    Safe,
    Caution,
    Advanced,
}


public enum OptionTiles
{
    None,
    Pictures,
    Colors,
}

public sealed record Display
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public string? GroupName { get; init; }

    /// <summary>Segoe Fluent Icons glyph shown beside the setting title (for example "\uE713").</summary>
    public string? Glyph { get; init; }

    public string? AddedInVersion { get; init; }

    /// <summary>A subjective preference shows its current value and never carries a Recommended role.</summary>
    public bool IsSubjectivePreference { get; init; }

    public bool CompactChildren { get; init; }

    public OptionTiles Tiles { get; init; } = OptionTiles.None;

    public IReadOnlyDictionary<string, string>? CrossGroupChildSettings { get; init; }
}
