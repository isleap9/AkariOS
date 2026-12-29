using System.IO.Compression;
using System.Text.Json;
using AkariOS.Core.Iso;
using AkariOS.Core.Machine;
using AkariOS.Core.Update;

namespace AkariOS.Core.Tests;

/// <summary>
/// IsoDownload against src\Core\IsoDownload.ps1 (Oracle/Invoke-IsoDownload.ps1): the real UUP Dump calls with
/// retries, the converter package and its run, Massgrave's catalogue, the Downloads search and Microsoft's download (its
/// SHA-256 table, the new Win11*.iso, the check; plan 2026-11-23-powershell-catch-up decision 5), with recorders in place
/// of the network and the converter; IsoDownload with recording fakes answering the same case. Compared: the calls
/// (Api, Package, Script, Ini (ConvertConfig.ini's bytes when the converter runs), Page, Sleep), the log and akari.log
/// lines, each action's result, the files left in the output folder.
/// </summary>
public sealed partial class IsoDownloadOracleTests
{
    // the case, Side: IsoShared.cs

    private static object Save(string? virtualEdition = null, string label = "Pro") => new
    {
        Do = "Save", Version = "25H2", Lang = "en-us",
        Build = new { Id = BuildId, Title = "Windows 11, version 25H2", Build = "26200.6584" },
        Target = new { Label = label, Code = "PROFESSIONAL", Virtual = virtualEdition ?? "" },
    };

    internal sealed record Output(List<string> Calls, List<string> Log, List<string> ErrLog, List<string> Results, List<string> Files);


    private static string B(bool ok) => ok ? "True" : "False";

    internal static Output Cs(Side s, Dictionary<string, object> c, Action<DownloadFakes>? tune = null)
    {
        var f = new DownloadFakes(s.Root, c);
        tune?.Invoke(f);
        var d = new IsoDownload(f.Parts);
        var results = new List<string>();
        var outDir = Path.Combine(s.Root, "out");
        foreach (var a in f.Case.GetProperty("Actions").EnumerateArray())
        {
            string P(string name) => a.GetProperty(name).GetString()!;
            switch (P("Do"))
            {
                case "Build":
                    var b = d.Build(P("Version"));
                    results.Add($"Build;Ok={B(b.Ok)};Value={(b.Ok ? $"{b.Value!.Id}|{b.Value.Title}|{b.Value.Build}" : "")};Message={f.Norm(b.Message)}");
                    break;
                case "Languages":
                    var l = d.Languages(P("Id"));
                    results.Add($"Languages;Ok={B(l.Ok)};Value={(l.Ok ? string.Join(",", l.Value!.Select(x => $"{x.Code}:{x.Name}")) : "")};Message={f.Norm(l.Message)}");
                    break;
                case "Editions":
                    var e = d.Editions(P("Id"), P("Lang"));
                    results.Add($"Editions;Ok={B(e.Ok)};Value={(e.Ok ? string.Join(",", e.Value!.Select(x => $"{x.Label}|{x.Code}|{x.Virtual}")) : "")};Message={f.Norm(e.Message)}");
                    break;
                case "Save":
                    var bd = a.GetProperty("Build");
                    var t = a.GetProperty("Target");
                    var r = d.SaveUup(P("Version"), new UupBuild(bd.GetProperty("Id").GetString()!, bd.GetProperty("Title").GetString()!, bd.GetProperty("Build").GetString()!, ""),
                        P("Lang"), new UupTarget(t.GetProperty("Label").GetString()!, t.GetProperty("Code").GetString()!, t.GetProperty("Virtual").GetString()!), outDir);
                    results.Add($"Save;Ok={B(r.Ok)};Value={f.Norm(r.Path ?? "")};Message={f.Norm(r.Message)}");
                    break;
                case "Catalogue":
                    var m = d.Catalogue();
                    results.Add($"Catalogue;Ok={B(m.Ok)};Value={string.Join(",", (m.Value ?? []).Select(x => $"{x.Product}|{x.Language}|{x.File}|{x.Url}"))};Message={f.Norm(m.Message)}");
                    break;
                case "Find":
                    results.Add($"Find;Value={f.Norm(d.FindDownloaded(P("File"), Path.Combine(s.Root, "downloads")) ?? "")}");
                    break;
                case "Hashes":
                    var h = d.MicrosoftHashes();
                    results.Add($"Hashes;Ok={B(h.Ok)};Value={string.Join(",", (h.Value ?? []).Select(x => $"{x.Language}|{x.Sha256}"))};Message={f.Norm(h.Message)}");
                    break;
                case "FindNew":
                    var since = Side.Now.AddMinutes(-a.GetProperty("Since").GetInt32());
                    results.Add($"FindNew;Value={f.Norm(d.FindNew(P("Pattern"), since, Path.Combine(s.Root, "downloads")) ?? "")}");
                    break;
                case "Check":
                    var rows = d.MicrosoftHashes().Value ?? [];
                    results.Add($"Check;Value={d.Check(Path.Combine(s.Root, "downloads", P("File")), rows)?.Language ?? ""}");
                    break;
            }
        }
        return new Output(f.Calls, [.. f.Log.Lines.Select(f.Norm)], [.. f.Log.FileLines.Select(f.Norm)], results, s.Files());
    }


    // ---- UUP Dump's API

    // ---- the converter

    // ---- Massgrave

    // ---- the browser's download

    // ---- Microsoft's download

    private static string MicrosoftFixture() => File.ReadAllText(Path.Combine(Repo.Root, "tests", "Fixtures", "Iso", "microsoft-windows11.html"));

    // every file Side writes holds "iso": a table with its SHA-256 matches them
    private static string MatchingPage() =>
        $"<table><tr><td>English International 64-bit</td><td>{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("iso"u8))}</td></tr></table>";

}

// DownloadFakes: IsoShared.cs
