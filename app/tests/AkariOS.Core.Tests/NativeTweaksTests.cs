using AkariOS.Core.Catalog;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>The Tweaks that came from the native app (ADR 0014's N3b-N8), in src/Tweaks for both apps since the port
/// (plan docs/plans/2026-12-06-port-native-features.md): each file's first line starts "# From the native app".</summary>
public sealed class NativeTweaksTests : IDisposable
{
    private readonly TestKey _key = new();

    public void Dispose() => _key.Dispose();

    /// <summary>Their paths, as the Loader sees them.</summary>
    internal static IReadOnlyList<string> Paths { get; } = [.. Files()];

    private static IEnumerable<string> Files()
    {
        var root = Path.Combine(Repo.Src, "Tweaks");
        return Directory.GetFiles(root, "*.ps1", SearchOption.AllDirectories).Where(IsNative)
            .Select(f => "src/Tweaks/" + Path.GetRelativePath(root, f).Replace('\\', '/'));
    }

    /// <summary>The file's header (its comment lines before the data) has a line "# From the native app…" (an
    /// Action's "# Action:" line comes first).</summary>
    internal static bool IsNative(string file) => File.ReadLines(file).Select(l => l.TrimStart('\uFEFF'))
        .TakeWhile(l => l.StartsWith('#')).Any(l => l.StartsWith("# From the native app", StringComparison.Ordinal));

    private static readonly IReadOnlyDictionary<string, ITweakCode> NoCode = new Dictionary<string, ITweakCode>();
    private static readonly LoadResult Embedded = BuiltInCatalog.Load(NoCode);
    private static readonly LoadResult Shared = BuiltInCatalog.Load(NoCode);

    private static IReadOnlyList<Tweak> Own => [.. Embedded.Tweaks.Where(t => Paths.Contains(t.Source))];

    /// <summary>The ones with a C# class in AkariOS.Catalog (rows per display: not data); the Tweaks tests run them.</summary>
    private static readonly string[] WithCode = ["gaming-auto-color-management"];

    /// <summary>A C# class's: the listed ones and every Optimize › Power plan setting (N8: powercfg, PowerSettings.cs).</summary>
    private static bool HasCode(Tweak t) => WithCode.Contains(t.Id) || (t.Section == "Optimize" && t.Category == "Power plan");

    [Fact]
    public void They_load_with_the_shared_ones_and_own_their_values()
    {
        // a Files folder holds what a Tweak's blocks read (N8's PowerSetting.ps1), not Tweaks: the Loader skips it
        Assert.Equal(Paths.Count(p => !p.Contains("/Files/", StringComparison.Ordinal)), Own.Count);
        // an id or a registry value two files share would be a Problem of one of them
        Assert.Equal(Shared.Problems.Select(p => $"{p.File}: {p.Message}"), Embedded.Problems.Select(p => $"{p.File}: {p.Message}"));
        Assert.Equal(Shared.Tweaks.Count, Embedded.Tweaks.Count);
    }

    [Fact]
    public void They_are_data_in_a_known_category_and_no_part_of_the_akarios_setup()
    {
        Assert.All(Own, t =>
        {
            Assert.Equal((t.Id, HasCode(t)), (t.Id, t.NeedsCode));
            Assert.False(t.AkariOS, t.Id);
            Assert.Contains(Shared.Tweaks, s => s.Section == t.Section && s.Category == t.Category);
        });
    }

    [Fact]
    public void Each_applies_and_goes_back_to_windows_default()
    {
        var reg = new RegistryEngine(_key.Paths);
        // the installs (N3b) are Actions with no rows: winget does them
        foreach (var t in Own.Where(t => !HasCode(t) && t.Kind != TweakKind.Action))
        {
            if (t.Kind == TweakKind.Choice)
            {
                // a registry Choice (N6): Apply writes its Recommended value (as the Runner), Revert its Default (null = deleted)
                var row = t.Registry![0];
                reg.SetValue(row.Path, row.Name!, t.Recommended, row.Type ?? "DWord");
                Assert.True(RegistryEngine.Matches(reg.Current(row), t.Recommended), t.Id);
                if (t.Default is null) reg.RemoveValue(row.Path, row.Name!);
                else reg.SetValue(row.Path, row.Name!, t.Default, row.Type ?? "DWord");
                Assert.True(RegistryEngine.Matches(reg.Current(row), t.Default), t.Id);
                continue;
            }
            reg.InvokeWhole(t.Registry!, TweakMode.Apply, 26100);
            Assert.Equal((t.Id, TweakState.Optimized), (t.Id, reg.State(t.Registry!, 26100)));
            reg.InvokeWhole(t.Registry!, TweakMode.Revert, 26100);
            Assert.Equal((t.Id, TweakState.Default), (t.Id, reg.State(t.Registry!, 26100)));
        }
    }
}
