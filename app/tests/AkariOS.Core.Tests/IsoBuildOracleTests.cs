using System.Text.Json;
using System.Text.RegularExpressions;
using AkariOS.Core.Apps;
using AkariOS.Core.Iso;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using AkariOS.Core.Update;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

/// <summary>
/// IsoBuild against src\Core\Iso.ps1 (Oracle/Invoke-IsoBuild.ps1): the real Open-AkariIsoSource, Mount-AkariIsoEdition,
/// Invoke-AkariIsoBuild and Clear-AkariIsoLeftover with recorders in place of every wrapper; IsoBuild with recording
/// fakes answering the same case. Each side has its own temp folder (the ISO drive, the output) and test key (the
/// image's hives). Compared: the ordered calls (one neutral vocabulary: DiskMount, WimImages, Export, Mount, Commit,
/// Discard, HiveLoad / HiveUnload, Read, Remove, Dism, Own, Trusted, Oscdimg), the log and akari.log lines, the
/// progress, each operation the build reports (stage, name, state, note), its report.json without timings, each
/// action's result, the marker left, the hives' registry state. The AkariOS step differs on purpose (an exe, not a
/// folder) and is left out here, its operation too (IsoBuildTests).
/// </summary>
public sealed partial class IsoBuildOracleTests
{
    // the case, Side, Json: IsoShared.cs

    // ---- what a side gives back

    internal sealed record Output(List<string> Calls, List<string> Log, List<string> ErrLog, List<string> Progress, List<string> Results, string Marker)
    {
        public List<string> Ops { get; init; } = [];
        public List<string> Report { get; init; } = [];
    }

    /// <summary>The AkariOS step's operation, named after what each app copies.</summary>
    private static readonly HashSet<string> AkariOSOps = ["AkariOS and its shortcuts", "AkariOS-Native.exe and its shortcuts"];

    /// <summary>A side's report.json as lines ('.stages[2].operations[0].state=Done'), without its times and the
    /// AkariOS operation; "(none)" when the build wrote none.</summary>
    internal static List<string> ReportLines(string root, Func<string, string> norm)
    {
        var file = Path.Combine(root, "out", "Win11-Akari.report.json");
        if (!File.Exists(file)) return ["(none)"];
        var lines = new List<string>();
        void Walk(JsonElement e, string at)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object:
                    if (e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && AkariOSOps.Contains(n.GetString()!)) return;
                    foreach (var p in e.EnumerateObject())
                        if (p.Name is not ("started" or "finished" or "seconds")) Walk(p.Value, $"{at}.{p.Name}");
                    break;
                case JsonValueKind.Array:
                    var i = 0;
                    foreach (var x in e.EnumerateArray()) Walk(x, $"{at}[{i++}]");
                    if (i == 0) lines.Add($"{at}=[]");
                    break;
                case JsonValueKind.String: lines.Add($"{at}={norm(e.GetString()!)}"); break;
                default: lines.Add($"{at}={e.GetRawText()}"); break;
            }
        }
        Walk(JsonDocument.Parse(File.ReadAllText(file)).RootElement, "");
        return lines;
    }

    private static bool NotAkariOS(string op) => !AkariOSOps.Contains(op.Split('|')[1]);

    private static string Show(JsonElement e) => string.Join(";", e.EnumerateObject().Select(p => $"{p.Name}=" + (p.Value.ValueKind switch
    {
        JsonValueKind.String => p.Value.GetString(),
        JsonValueKind.Array => string.Join(",", p.Value.EnumerateArray().Select(i => i.GetString())),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => p.Value.GetRawText(),
    })));


    /// <param name="wizard">native only: the choices changed before the build (the wizard's groups, the AkariOS bake)</param>
    internal static Output Cs(Side s, Dictionary<string, object> c, Action<IsoFakes>? tune = null, Func<IsoChoices, IsoChoices>? wizard = null)
    {
        var f = new IsoFakes(s, c);
        tune?.Invoke(f);
        var b = new IsoBuild(f.Parts);
        var results = new List<string>();
        if (c.TryGetValue("Marker", out var m))
            File.WriteAllText(f.Parts.Marker, Json(m).Replace("<root>", s.Root.Replace(@"\", @"\\")));
        var outDir = Path.Combine(s.Root, "out");
        var iso = Path.Combine(s.Root, "Win11.iso");
        IsoSource? opened = null;
        var ch = Choices(c);
        string[] List(string k) => ch.TryGetValue(k, out var v) ? (string[])v : [];
        foreach (var a in (string[])c["Actions"])
        {
            switch (a)
            {
                case "Open":
                    try
                    {
                        opened = b.Open(iso, outDir);
                        results.Add($"Action=Open;Error=;Image={f.Norm(opened.Image)};Editions=" +
                            string.Join(",", opened.Editions.Select(e => $"{e.Index}|{e.Name}|{e.Version}|{(e.Supported ? "True" : "False")}")));
                    }
                    catch (IsoException e) { results.Add($"Action=Open;Error={f.Norm(e.Message)};Image=;Editions="); }
                    break;
                case "Mount":
                    var err = "";
                    try { b.MountEdition(opened!.Work, opened.Image, (int)ch["Index"]); }
                    catch (Exception e) { err = f.Norm(e.Message); }
                    results.Add($"Action=Mount;Error={err}");
                    break;
                case "Build":
                    var choices = new IsoChoices
                    {
                        OutDir = outDir, Iso = iso, Image = opened?.Image ?? "", Index = (int)ch["Index"], Edition = (string)ch["Edition"],
                        Apps = List("Apps"), Features = List("Features"), Capabilities = List("Capabilities"), Packages = List("Packages"),
                        AkariExe = ch.TryGetValue("AkariOS", out var ak) && ak is true ? f.MakeExe() : null,
                        Unattend = ch.TryGetValue("Unattend", out var u) ? System.Text.Encoding.UTF8.GetBytes((string)u) : null,
                        Settings = ch.TryGetValue("Settings", out var st) ? (IsoBuildSettings)st : new(),
                        // the wizard
                        Groups = ch.TryGetValue("Groups", out var gr) ? (string[])gr : null,
                        AppPatterns = ch.TryGetValue("AppPatterns", out var ap) ? (string[])ap : null,
                        FirstSignIn = ch.TryGetValue("FirstSignIn", out var fs) && fs is true,
                        ImageBuild = ch.TryGetValue("ImageBuild", out var ib) ? (int)ib : 0,
                    };
                    if (wizard is not null) choices = wizard(choices);
                    var r = b.Build(choices, f.Progress, f.Operations);
                    f.Report = r.Report;
                    results.Add($"Action=Build;Ok={(r.Ok ? "true" : "false")};Path={f.Norm(r.Path ?? "")};Message={f.Norm(r.Message)}");
                    break;
                case "Leftover":
                    b.ClearLeftover();
                    results.Add("Action=Leftover");
                    break;
            }
        }
        var marker = "";
        if (File.Exists(f.Parts.Marker))
        {
            var j = JsonDocument.Parse(File.ReadAllText(f.Parts.Marker)).RootElement;
            marker = f.Norm($"{j.GetProperty("Mount").GetString()}|{j.GetProperty("Image").GetString()}|{j.GetProperty("Index").GetRawText()}");
        }
        return new Output(f.Calls, [.. f.Log.Lines.Select(f.Norm)], [.. f.Log.FileLines.Select(f.Norm)], f.ProgressLines, results, marker)
        {
            Ops = [.. f.Ops.Select(o => f.Norm($"{o.Stage}|{o.Name}|{o.State}|{o.Note}")).Where(NotAkariOS)],
            Report = ReportLines(s.Root, f.Norm),
        };
    }


    // ---- Open-AkariIsoSource

    // ---- Mount-AkariIsoEdition

    // ---- Invoke-AkariIsoBuild

    /// <summary>A component store for Minimal's pruning: its metadata, the three runtimes it needs, one component.</summary>
    private static readonly string[] StoreFiles =
    [
        @"Windows\WinSxS\Manifests\a.manifest",
        @"Windows\WinSxS\amd64_microsoft.windows.common-controls_6595b64144ccf1df_6.0_none_1\comctl32.dll",
        @"Windows\WinSxS\amd64_microsoft.windows.gdiplus_6595b64144ccf1df_1.1_none_1\gdiplus.dll",
        @"Windows\WinSxS\amd64_microsoft-windows-servicingstack_31bf3856ad364e35_10.0_none_1\a.dll",
        @"Windows\WinSxS\amd64_microsoft-windows-notepad_31bf3856ad364e35_10.0_none_1\notepad.exe",
        @"Windows\System32\Recovery\winre.wim",
    ];

    public static TheoryData<string> GroupIds => [.. IsoWizard.Groups(new FolderSourceFiles(Repo.Root)).Select(g => g.Id)];

    // ---- the build settings (native batch I3, PowerShell P6)

    private static Dictionary<string, object> WithSettings(IsoBuildSettings settings, Action<Dictionary<string, object>>? change = null) =>
        Case(x => { Choices(x)["Settings"] = settings; change?.Invoke(x); });



    private static Dictionary<string, object> DismFailures() => Case(c =>
    {
        var ch = Choices(c);
        ch["Features"] = new[] { "Windows-Defender-Default-Definitions" };
        ch["Apps"] = new[] { "Microsoft.BingNews_4.55.1.0_x64__8wekyb3d8bbwe" };
        ch["Capabilities"] = new[] { "Media.WindowsMediaPlayer~~~~0.0.12.0" };
        ch["Packages"] = new[] { "Some-Package~31bf3856ad364e35~amd64~~1.0" };
        c["DismCodes"] = new Dictionary<string, int>
        {
            ["Disable-Feature"] = 50, ["Remove-Capability"] = 3010, ["Remove-Package"] = -2146498555, ["Remove-ProvisionedAppxPackage"] = 2,
            ["Enable-Feature"] = 1, ["Cleanup-Image"] = 5,
        };
    });

    private static Dictionary<string, object> Denials() => Case(c =>
    {
        Choices(c)["Groups"] = new[] { "Tiny11Settings", "NoSponsoredApps", "WindowsAI" };
        Choices(c)["Apps"] = new[] { "Microsoft.BingNews_4.55.1.0_x64__8wekyb3d8bbwe" };
        c["Denied"] = new[]
        {
            // the keys themselves, not their parent: the build reads the parent's subkeys
            @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", $@"{Store}\InboxApplications\Microsoft.BingNews_4.55.1.0_x64__8wekyb3d8bbwe",
            $@"{Store}\InboxApplications\MicrosoftWindows.Client.CoreAI_1000.0.0.0_x64__cw5n1h2txyewy",
            @"NTUSER\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager\Subscriptions",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace",
        };
    });

}

// IsoFakes: IsoShared.cs
