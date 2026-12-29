using AkariOS.Core.Apps;
using AkariOS.Core.Iso;
using static AkariOS.Core.Tests.IsoBuildOracleTests;

namespace AkariOS.Core.Tests;

/// <summary>IsoBuild where the native app differs on purpose from the port or the oracle leaves it out: AkariOS as the
/// running exe, the answer file, the ADK's setup, the hive unload retries, the image reads.</summary>
public sealed class IsoBuildTests
{
    [Fact]
    public void Lists_the_image_apps_without_frameworks_and_only_installed_capabilities()
    {
        var c = Case();
        using var s = new Side(c);
        var f = new IsoFakes(s, c);
        var b = new IsoBuild(f.Parts);
        Assert.Equal(["Microsoft.BingNews", "Microsoft.SecHealthUI", "Microsoft.Copilot", "Microsoft.WindowsCalculator"], b.Apps("m").Select(a => a.Name));
        var image = new CapabilitiesImage(f);
        Assert.Equal(["A"], new IsoBuild(f.Parts with { Image = image }).Capabilities("m").Select(x => x.Name));
        Assert.Equal(["A"], new IsoBuild(f.Parts with { Image = image }).Items("m").Capabilities.Select(x => x.Name));
    }

    [Fact]
    public void Copies_each_image_apps_logo_out_of_the_mounted_image()
    {
        var c = Case();
        using var s = new Side(c);
        var mount = Path.Combine(s.Root, "mount");
        var app = Path.Combine(mount, "Program Files", "WindowsApps", "Microsoft.BingNews_1.0_x64__8wekyb3d8bbwe");
        Directory.CreateDirectory(Path.Combine(app, "Assets"));
        File.WriteAllText(Path.Combine(app, "AppxManifest.xml"),
            """<Package xmlns="x"><Applications><Application><VisualElements Square44x44Logo="Assets\Small.png" /></Application></Applications></Package>""");
        File.WriteAllText(Path.Combine(app, "Assets", "Small.scale-100.png"), "logo");
        var logos = new IsoBuild(new IsoFakes(s, c).Parts).AppLogos(mount,
            [new("Microsoft.BingNews", "Microsoft.BingNews_1.0_x64__8wekyb3d8bbwe"), new("Microsoft.Missing", "Microsoft.Missing_1.0_x64__8wekyb3d8bbwe")],
            Path.Combine(s.Root, "logos"));
        Assert.Equal(["Microsoft.BingNews"], logos.Keys);
        Assert.Equal(Path.Combine(s.Root, "logos", "Microsoft.BingNews.png"), logos["Microsoft.BingNews"]);
        Assert.Equal("logo", File.ReadAllText(logos["Microsoft.BingNews"]));
    }

    // ---- the build settings (batch I3, native only)

    private static Dictionary<string, object> WithSettings(IsoBuildSettings settings, Action<Dictionary<string, object>>? change = null) =>
        Case(x => { Choices(x)["Settings"] = settings; change?.Invoke(x); });

    [Fact]
    public void Says_the_settings_as_review_lines() => Assert.Equal(
        ["Compression: Recovery ESD (smallest, slowest)", "Turbo feature removal: On", "Remove leftover image data: Off", ".NET 3.5's setup files on the ISO: Kept", "This PC's drivers: Not added"],
        new IsoBuildSettings { Compression = IsoCompression.Recovery, Turbo = true }.Lines());

    private sealed class CapabilitiesImage(IImage inner) : IImage
    {
        public IReadOnlyList<WimImage> Images(string wim) => inner.Images(wim);
        public void Export(string source, int index, string dest, string compression) => inner.Export(source, index, dest, compression);
        public void Mount(string wim, int index, string mount) => inner.Mount(wim, index, mount);
        public void Commit(string mount) => inner.Commit(mount);
        public void Discard(string mount) => inner.Discard(mount);
        public IReadOnlyList<ImageApp> ProvisionedApps(string mount) => inner.ProvisionedApps(mount);
        public IReadOnlyList<DismItem> Features(string mount) => inner.Features(mount);
        public IReadOnlyList<DismItem> Capabilities(string mount) => [new("A", "Installed"), new("B", "NotPresent"), new("C", "Staged")];
        public IReadOnlyList<DismItem> Packages(string mount) => inner.Packages(mount);
        public int Remove(string mount, string kind, string name) => inner.Remove(mount, kind, name);
        public int Dism(IReadOnlyList<string> arguments) => inner.Dism(arguments);
    }
}
