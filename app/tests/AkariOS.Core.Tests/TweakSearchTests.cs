using AkariOS.Core.Sources;
using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

public class TweakSearchTests
{
    private static Tweak T(string id, string name, string? description = null, string category = "Gaming",
        RegistryRow[]? rows = null, ChoiceValue[]? choices = null) => new()
    {
        Id = id, Name = name, Description = description, Section = "Optimize", Category = category, Source = $"src/Tweaks/{id}.ps1",
        Registry = rows, Choices = choices ?? [],
    };

    private static RegistryRow Row(string path, string? name) => new(path, name, "DWord", 1u, OsValue.Both(null), name is null);

    private static IEnumerable<string> Ids(IReadOnlyList<Tweak> list, string q) => TweakSearch.Find(list, q).Select(m => m.Tweak.Id);

    [Fact]
    public void The_best_match_comes_first()
    {
        Tweak[] list =
        [
            T("words", "Hover", "a mouse thing that is fast"),
            T("description", "Pointer", "the mouse speed"),
            T("target", "Other", rows: [Row(@"HKCU:\A", "MouseSpeed")]),
            T("option", "Picks", choices: [new(1u, "Mouse", null)]),
            T("page", "Input", category: "Mouse"),
            T("inside", "Dormouse"),
            T("word", "Fast mouse"),
            T("start", "Mouse time"),
        ];
        Assert.Equal(["start", "word", "inside", "page", "option", "target", "words", "description"], Ids(list, "MOUSE"));
        // several words, each anywhere
        Assert.Equal(["words"], Ids(list, "fast hover"));
    }

    [Fact]
    public void A_registry_value_names_itself()
    {
        Tweak[] list =
        [
            T("gpu", "Scheduling", rows: [Row(@"HKLM:\SYSTEM\GraphicsDrivers", "HwSchMode")]),
            T("key", "Menu", rows: [Row(@"HKLM:\SOFTWARE\Classes\shellex\Extract", null)]),
        ];
        Assert.Equal([new TweakMatch(list[0], "HwSchMode")], TweakSearch.Find(list, "hwsch"));
        Assert.Equal([new TweakMatch(list[1], "Extract")], TweakSearch.Find(list, "extract"));
        // a path only when the query is one
        Assert.Empty(Ids(list, "GraphicsDrivers"));
        Assert.Equal(["gpu"], Ids(list, @"GraphicsDrivers\Hw"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("zzz")]
    public void Nothing_found(string q) => Assert.Empty(Ids([T("a", "A")], q));

    [Fact]
    public void Everything_the_catalogues_own_search_finds_is_found()
    {
        var list = Catalogue.Tweaks(BuiltInCatalog.Load(new Dictionary<string, ITweakCode>()).Tweaks, new FakeSystem());
        foreach (var q in new[] { "game", "power*plan", "windows update", "defender", "dns" })
            Assert.Empty(Catalogue.List(list, "", q).Select(t => t.Id).Except(Ids(list, q)));
        Assert.Contains("gaming-hags", Ids(list, "HwSchMode"));
    }
}
