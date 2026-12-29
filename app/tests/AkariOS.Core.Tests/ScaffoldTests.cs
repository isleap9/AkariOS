using System.Text.RegularExpressions;
using AkariOS.Core;
using AkariOS.Core.Catalog;

namespace AkariOS.Core.Tests;

public class ScaffoldTests
{
    [Fact]
    public void Version_is_the_PowerShell_apps()
    {
        var ps = File.ReadAllText(Path.Combine(Repo.Src, "Core", "Version.ps1"));
        var expected = Regex.Match(ps, "AkariVersion = '([^']+)'").Groups[1].Value;
        Assert.Equal(expected, AkariInfo.Version);
    }

    [Fact]
    public void The_catalog_is_compiled_CSharp_with_no_embedded_PowerShell_files()
    {
        var embedded = AkariInfo.EmbeddedPaths();
        Assert.DoesNotContain(embedded, p => p.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".psd1", StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(BuiltInTweaks.Tweaks);
        Assert.NotEmpty(BuiltInTweaks.Groups);
    }
}
