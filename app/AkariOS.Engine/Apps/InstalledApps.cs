using System.Globalization;
using System.Text.RegularExpressions;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Apps;

/// <summary>A Store app of one user: its package, what Windows calls it, its logo's file.</summary>
public sealed record StoreAppInfo(string Name, string FullName, string FamilyName, string DisplayName, string Publisher, string Version, string? Logo);

/// <summary>
/// An app the Uninstaller lists (native only, after Akari Dash). A Store app: <paramref name="Package"/> = its package name.
/// A program: its Uninstall key, its command (<paramref name="Quiet"/> = the app's own silent one), an MSI's product code.
/// PerUser = under HKCU: it is removed as the user, never elevated (the key is the user's to write). Size in KB, 0 = not said.
/// </summary>
public sealed record InstalledApp(string Key, string Name, string Publisher, string Version, bool IsStore, string Package, string? IconFile,
    string Command, bool Quiet, string ProductCode, bool PerUser, long SizeKb);

/// <summary>Starts a program as the user at the desktop, not elevated, and waits for it: its exit code.</summary>
public interface IUserProcess
{
    int Run(string file, string arguments);

    /// <summary>Started as the user, not waited for: its process id (Competitive Mode).</summary>
    int Launch(string file, string arguments, string? folder) => throw new NotSupportedException("this one can't start programs without waiting");
}

public enum UninstallKind { Done, Pending, Failed }

public sealed record UninstallResult(UninstallKind Kind, string Message = "", bool Restart = false);

/// <summary>The Uninstaller's rules: what is listed, how each is removed. Reads the registry; the parts that run anything
/// are handed in.</summary>
public static partial class InstalledApps
{
    private const string Uninstall = @"Microsoft\Windows\CurrentVersion\Uninstall";

    // this app's own setup (build/AkariOS-Native.iss): it can't remove itself while it runs
    private const string OwnKey = "{0A7FCC6D-64EC-4705-8CD8-361EF14DE846}_is1";

    public static IReadOnlyList<(string Path, bool PerUser)> Roots { get; } =
        [($@"HKLM:\SOFTWARE\{Uninstall}", false), ($@"HKLM:\SOFTWARE\WOW6432Node\{Uninstall}", false), ($@"HKCU:\Software\{Uninstall}", true)];

    /// <summary>The programs: their Uninstall keys but components, updates, what says it can't be removed, and AkariOS
    /// itself; a program listed twice once. An unreadable key is left out.</summary>
    public static IReadOnlyList<InstalledApp> Programs(RegistryEngine registry)
    {
        var list = new List<InstalledApp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (root, perUser) in Roots)
        {
            IReadOnlyList<string> keys;
            try { keys = registry.SubKeys(root); }
            catch (Exception e) when (IsRead(e)) { continue; }
            foreach (var k in keys)
                try
                {
                    if (Program(registry, $@"{root}\{k}", k, perUser) is { } a && seen.Add($"{a.Name}|{a.Version}|{a.Publisher}")) list.Add(a);
                }
                catch (Exception e) when (IsRead(e)) { }
        }
        return list;
    }

    private static bool IsRead(Exception e) => e is UnauthorizedAccessException or System.Security.SecurityException or IOException;

    private static InstalledApp? Program(RegistryEngine registry, string path, string key, bool perUser)
    {
        string S(string name) => (registry.GetValue(path, name) as string)?.Trim() ?? "";
        bool On(string name) => registry.GetValue(path, name) is uint and not 0 || S(name) == "1";
        var name = S("DisplayName");
        if (name.Length == 0 || key.Equals(OwnKey, StringComparison.OrdinalIgnoreCase)) return null;
        if (On("SystemComponent") || On("NoRemove") || S("ParentKeyName").Length > 0 || S("ReleaseType") is "Update" or "Hotfix" or "Security Update") return null;
        var (normal, quiet) = (S("UninstallString"), S("QuietUninstallString"));
        var code = On("WindowsInstaller") && Guid.TryParseExact(key, "B", out _) ? key : MsiCode(normal);
        if (normal.Length == 0 && quiet.Length == 0 && code.Length == 0) return null;
        var size = registry.GetValue(path, "EstimatedSize") is uint kb ? kb : 0;
        return new InstalledApp(path, name, S("Publisher"), S("DisplayVersion"), false, "", IconPath(S("DisplayIcon")),
            quiet.Length > 0 ? quiet : normal, quiet.Length > 0, code, perUser, size);
    }

    /// <summary>The Store apps of the user, those Windows needs left out.</summary>
    public static IReadOnlyList<InstalledApp> StoreApps(IEnumerable<StoreAppInfo> apps) =>
        [.. apps.Where(a => !AppPackages.IsNever(a.Name) && !AppPackages.NonRemovableStore.Contains(a.Name, StringComparer.OrdinalIgnoreCase))
            .Select(a => new InstalledApp($"store:{a.FamilyName}", PackageName(a.DisplayName, a.Name), a.Publisher, a.Version, true, a.Name, a.Logo, "", true, "", false, 0))];

    /// <summary>A package's name to show: Windows' own, or, when it couldn't resolve it, the package's without its publisher.</summary>
    public static string PackageName(string display, string package)
    {
        if (display.Trim().Length > 0 && !display.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) return display.Trim();
        var dot = package.IndexOf('.');
        return dot > 0 && dot < package.Length - 1 ? package[(dot + 1)..] : package;
    }

    /// <summary>The file of a DisplayIcon ("C:\App\app.exe",0), or null.</summary>
    public static string? IconPath(string displayIcon)
    {
        var p = displayIcon.Trim();
        var comma = p.LastIndexOf(',');
        if (comma > 0 && int.TryParse(p[(comma + 1)..].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)) p = p[..comma];
        p = p.Trim().Trim('"').Trim();
        return p.Length == 0 ? null : Environment.ExpandEnvironmentVariables(p);
    }

    [GeneratedRegex(@"msiexec(\.exe)?""?\s.*(\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\})", RegexOptions.IgnoreCase)]
    private static partial Regex MsiPattern();

    /// <summary>The product code of an msiexec command, or "".</summary>
    public static string MsiCode(string command) => MsiPattern().Match(command) is { Success: true } m ? m.Groups[2].Value : "";

    /// <summary>What is started to remove a program: its own silent command, msiexec for an MSI (silent), else its own
    /// uninstaller with its window.</summary>
    public static (string File, string Arguments) Command(InstalledApp a) =>
        !a.Quiet && a.ProductCode.Length > 0 ? ("msiexec.exe", $"/x {a.ProductCode} /qn /norestart") : Split(a.Command);

    /// <summary>A command line as its program and arguments: quoted, or up to the first ".exe", or the first space.</summary>
    public static (string File, string Arguments) Split(string command)
    {
        var c = Environment.ExpandEnvironmentVariables(command.Trim());
        if (c.StartsWith('"') && c.IndexOf('"', 1) is > 1 and var end) return (c[1..end], c[(end + 1)..].Trim());
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0) return (c[..(exe + 4)].Trim().Trim('"'), c[(exe + 4)..].Trim());
        var space = c.IndexOf(' ');
        return space < 0 ? (c, "") : (c[..space], c[(space + 1)..].Trim());
    }

    /// <summary>
    /// Removes it. A Store app: for every user, its provisioned copy too (AppPackages.Remove). A program: its command, then
    /// whether its Uninstall key is gone decides; many uninstallers end before their work does, so it is looked for
    /// <paramref name="tries"/> seconds. Still there = Pending (its own window, or a restart, finishes it).
    /// </summary>
    public static UninstallResult Remove(InstalledApp a, RegistryEngine registry, AppPackages? store, IExe? exe, IUserProcess? user, Action<TimeSpan> sleep, int tries = 30)
    {
        try
        {
            if (a.IsStore)
            {
                TweakServices.Need(store, "Store apps").Remove(a.Package);
                return new(UninstallKind.Done);
            }
            var (file, arguments) = Command(a);
            if (file.Length == 0) return new(UninstallKind.Failed, "it has no uninstall command");
            var code = a.PerUser
                ? TweakServices.Need(user, "user processes").Run(file, arguments)
                : TweakServices.Need(exe, "programs").Run(file, arguments, capture: false).ExitCode;
            var restart = code is 3010 or 1641;
            var ok = code == 0 || restart || code == 1605;
            for (var i = 0; ; i++)
            {
                if (!registry.KeyExists(a.Key)) return new(UninstallKind.Done, "", restart);
                if (!ok || i >= tries) break;
                sleep(TimeSpan.FromSeconds(1));
            }
            return code switch
            {
                1602 => new(UninstallKind.Failed, "it was cancelled"),
                1618 => new(UninstallKind.Failed, "another installation is running: try again when it is done"),
                _ when !ok => new(UninstallKind.Failed, $"its uninstaller ended with code {code}"),
                _ => new(UninstallKind.Pending, restart ? "restart Windows to finish" : "its uninstaller has ended or handed over, but it is still listed: finish it in its own window, then Refresh", restart),
            };
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new(UninstallKind.Failed, e.Message);
        }
    }

    /// <summary>"12.3 MB"; "" when it isn't said.</summary>
    public static string SizeText(long kb) => kb <= 0 ? "" : kb < 1024 ? $"{kb} KB"
        : kb < 1024 * 1024 ? $"{kb / 1024.0:0.#} MB" : $"{kb / 1024.0 / 1024.0:0.#} GB";
}
