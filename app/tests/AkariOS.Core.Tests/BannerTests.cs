using AkariOS.Core.Runs;
using AkariOS.Core.Sources;

namespace AkariOS.Core.Tests;

/// <summary>The console banner's logo (Get-AkariBannerArt): src/Assets/ascii.txt scaled down the same way.</summary>
public sealed class BannerTests
{
    [Fact]
    public void No_art_gives_no_rows_and_strokes_split_dots_from_lines()
    {
        Assert.Empty(Banner.Art("\n  \n"));
        Assert.Equal([("..", false), ("++=", true), (" .", false)], Banner.Strokes("..++= ."));
    }
}
