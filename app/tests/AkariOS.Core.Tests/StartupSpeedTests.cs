using AkariOS.Core.Data;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Tests;

/// <summary>
/// The startup speed work (plan docs/plans/2026-12-05-startup-speed.md, N1 and N2): -like's fast path and cached
/// patterns give the same answers, and the Tweaks are read once however many threads ask.
/// </summary>
public class StartupSpeedTests
{
    [Theory]
    [InlineData("Microsoft.BingNews", "Microsoft.BingNews", true)]
    [InlineData("microsoft.bingnews", "Microsoft.BingNews", true)]
    [InlineData("Microsoft.BingNews2", "Microsoft.BingNews", false)]
    [InlineData("Microsoft.BingNews", "Microsoft.Bing*", true)]
    [InlineData("Hello.Face.20134", "Hello.Face.*", true)]
    [InlineData("App.StepsRecorder", "App.Steps?ecorder", true)]
    [InlineData("abc", "a[a-c]c", true)]
    [InlineData("adc", "a[a-c]c", false)]
    [InlineData("a*c", "a`*c", true)]
    [InlineData("abc", "a`*c", false)]
    [InlineData("a.c", "a.c", true)]
    [InlineData("abc", "a.c", false)]
    [InlineData("", "", true)]
    [InlineData("x", "", false)]
    public void Like_matches_as_PowerShell(string text, string pattern, bool expected)
    {
        Assert.Equal(expected, DataValues.Like(text, pattern));
        // the cached pattern answers the same the second time
        Assert.Equal(expected, DataValues.Like(text, pattern));
    }

    [Fact]
    public void Like_with_null_is_false()
    {
        Assert.False(DataValues.Like(null, "*"));
        Assert.False(DataValues.Like("x", null));
    }

    [Fact]
    public async Task Loaded_is_read_once_across_threads()
    {
        var engine = new Engine
        {
            Files = new FolderSourceFiles(Repo.Root), Registry = null!, System = null!, Log = null!, Remembered = null!,
            Explorer = null!, Presets = null!, Codes = new Dictionary<string, ITweakCode>(), IsAdmin = () => false,
        };
        var background = engine.LoadInBackground();
        var others = Enumerable.Range(0, 4).Select(_ => Task.Run(() => engine.Loaded)).ToArray();
        var first = await background;
        foreach (var t in others) Assert.Same(first, await t);
        Assert.Same(first, engine.Loaded);
        Assert.NotEmpty(first.Tweaks);
    }
}
