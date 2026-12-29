using System.IO.Compression;
using System.Text.RegularExpressions;
using AkariOS.Core.Machine;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;
using static AkariOS.Catalog.Tests.BlockLines;

namespace AkariOS.Catalog.Tests.Tools;

/// <summary>Tools › Refresh's restart to BIOS and Tools › Drivers (N8): the driver installs and the controller overclock.</summary>
public sealed partial class ToolsTests
{
    private const string NvidiaLookup = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid=120&pfid=929&osID=57&languageCode=1033&isWHQL=1&dch=1&sort1=0&numberOfResults=1";
    private const string NvidiaAnswer = """{"Success":"1","IDS":[{"downloadInfo":{"Success":"1","ID":"237922","Version":"566.36","Name":"GeForce Game Ready Driver"}}]}""";

    private void Nvidia()
    {
        _h.Pc.Gpus = [new Gpu(@"HKLM:\x", "GeForce", "NVIDIA")];
        _h.Http.Pages[NvidiaLookup] = NvidiaAnswer;
    }

    private const string AmdPage = "https://www.amd.com/en/support/download/drivers.html";
    private const string AmdSetup = "https://drivers.amd.com/drivers/installer/24.30/whql/amd-software-adrenalin-edition-24.12.1-minimalsetup-241204_web.exe";

    /// <summary>A driver package's folder as 7-Zip unpacks it (both sides' fake 7-Zip copies it); the C# fake also keeps
    /// what each installer found in the unpacked folder (the PowerShell side's "snap" lines).</summary>
    private (string Folder, List<string> Snaps) Package(string snapshot, params string[] files)
    {
        var folder = _h.Folder("package");
        foreach (var (name, text) in files.Select(f => (f.Split('=', 2)[0], f.Split('=', 2).ElementAtOrDefault(1) ?? "")))
        {
            var p = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, text);
        }
        Files(@"%ProgramFiles%\7-Zip\7z.exe");
        var snaps = new List<string>();
        _h.Exe.Result = (path, args) =>
        {
            if (Path.GetFileName(path) == "7z.exe" && args.StartsWith("x ", StringComparison.Ordinal))
            {
                var to = Regex.Match(args, "\"?-o([^\"\\s]+)").Groups[1].Value;
                foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    var target = Path.Combine(to, Path.GetRelativePath(folder, f));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(f, target, overwrite: true);
                }
            }
            // msiexec: the PowerShell side starts it through Start-Process, not Invoke-AkariExe
            else if (Path.GetFileName(path) != "msiexec.exe")
            {
                var snap = snapshot.Replace("%SystemRoot%", _cs.Windows).Replace("%SystemDrive%", _h.Engine.Services.SystemDrive.TrimEnd('\\'));
                if (Directory.Exists(snap))
                    snaps.AddRange(Directory.EnumerateFiles(snap, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase)
                        .Select(f => $"snap {Drive(_cs.Vars(f), _h.Engine.Services.SystemDrive)}|{File.ReadAllText(f)}"));
            }
            return new(0, "");
        };
        return (folder, snaps);
    }

    private static string Drive(string text, string drive) => text.Replace(drive.TrimEnd('\\'), "%SystemDrive%", StringComparison.OrdinalIgnoreCase);

    private string[] DriverArgs(string snapshot, string unpack, string psDrive) =>
        ["-Unpack", unpack, "-Snapshot", snapshot.Replace("%SystemRoot%", _ps.Windows).Replace("%SystemDrive%", psDrive), "-SystemDrive", psDrive];

    /// <summary>A file in each side's user Downloads (= the user folder here), with its last write time.</summary>
    private void Download(string name, DateTime written)
    {
        foreach (var r in new[] { _cs, _ps })
        {
            var p = Path.Combine(r.User, name);
            File.WriteAllText(p, "");
            File.SetLastWriteTimeUtc(p, written);
        }
    }

    private const string AmdPackage = "amd-software-adrenalin-edition-24.12.1-win10-win11-dec5-rdna.exe";

}
