using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.Catalog.OneClick.Finish;

/// <summary>src/Tweaks/OneClick/Finish/Registry.ps1: src/OneClick/reg.reg, the AkariOS settings file, read with
/// RegReader and written through the registry engine in the file's order (the PowerShell app imports it with reg.exe):
/// HKEY_CURRENT_USER is the real user's, a [-key] deletes it with its contents, "name"=- deletes a value. A value
/// Windows refuses is logged and the rest still written; the refused key's values are then written as TrustedInstaller
/// (HKLM: a policy key) or the real user (HKCU), as the PowerShell block does, and the Action fails when any still
/// aren't there. An Action: a whole settings file, no single Default. One-click's picks leave some AkariOS Tweaks out:
/// the saved Run's RegSkip (TweakServices.RegSkip) names their values, left out here too (Remove-AkariRegTextValues).</summary>
[TweakCode("oneclick-registry")]
public sealed class ImportRegFile : ITweakCode
{
    public const string File = "src/OneClick/reg.reg";

    /// <summary>A key as one comparable text (ConvertTo-AkariRegKeyText): lower case, ControlSet001 as CurrentControlSet.</summary>
    public static string KeyText(string tweakPath) =>
        tweakPath.TrimEnd('\\').ToLowerInvariant().Replace(@"\controlset001\", @"\currentcontrolset\");

    /// <summary>The '&lt;path&gt;|&lt;name&gt;' list as lookups: whole keys ('&lt;path&gt;|') and values.</summary>
    public static (HashSet<string> Keys, HashSet<string> Values) SkipSets(IEnumerable<string> skip)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in skip)
        {
            var i = s.LastIndexOf('|');
            if (i < 0) continue;
            var path = s[..i];
            if (path.StartsWith("HKCR:", StringComparison.OrdinalIgnoreCase)) path = @"HKLM:\SOFTWARE\Classes" + path[5..];
            var key = KeyText(path);
            var name = s[(i + 1)..];
            if (name.Length == 0) keys.Add(key); else values.Add($"{key}|{name.ToLowerInvariant()}");
        }
        return (keys, values);
    }

    // a .reg value as a Registry row for the refused keys' retry (ConvertTo-AkariRegRows / ConvertTo-AkariRegRow:
    // only types AkariOS has a row for; a deleted value gives none)
    private static RegistryRow? RowOf(string path, RegFileValue v)
    {
        var type = v.Kind switch
        {
            RegistryValueKind.String => "String",
            RegistryValueKind.ExpandString => "ExpandString",
            RegistryValueKind.MultiString => "MultiString",
            RegistryValueKind.DWord => "DWord",
            RegistryValueKind.QWord => "QWord",
            RegistryValueKind.Binary => "Binary",
            RegistryValueKind.None => "None",
            _ => null,
        };
        return type is null ? null : new RegistryRow(path, v.Name, type, v.Data, OsValue.Both(null), false);
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var (skipKeys, skipValues) = SkipSets(c.Services.RegSkip?.Invoke() ?? []);
        var refused = new List<(RegFileKey Key, string Path)>();
        void Try(string what, Action write, Action onFail)
        {
            try { write(); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException)
            {
                onFail();
                c.Log.Write($"Kept by Windows: {what} ({e.Message})");
                c.Log.WriteFile($"reg.reg: kept by Windows: {what} ({e.Message})");
            }
        }
        foreach (var key in RegReader.Parse(RegReader.Decode(c.Files.ReadBytes(File))).Keys)
        {
            var path = RegReader.ToTweakPath(key.Path);
            var text = KeyText(path);
            if (skipKeys.Contains(text)) continue;
            var failed = false;
            void TryKey(string what, Action write) => Try(what, write, () => failed = true);
            if (key.Delete)
            {
                TryKey(path, () => c.Registry.DeleteKey(path));
            }
            else
            {
                TryKey(path, () => c.Registry.CreateKey(path));
                foreach (var v in key.Values)
                {
                    if (skipValues.Contains($"{text}|{v.Name.ToLowerInvariant()}")) continue;
                    if (v.Delete) TryKey($@"{path}\{v.Name}", () => c.Registry.RemoveValue(path, v.Name));
                    else TryKey($@"{path}\{v.Name}", () => c.Registry.SetValue(path, v.Name, v.Data, v.Kind.ToString()));
                }
            }
            if (failed) refused.Add((key, path));
        }
        // the rest of the file is in: keys Windows refused an admin's import get their values written as
        // TrustedInstaller (HKLM: a policy key) or the real user / admin (HKCU); a key still not there is refused
        var remaining = new List<string>();
        foreach (var (key, path) in refused)
        {
            var rows = new List<RegistryRow>();
            if (!key.Delete)
            {
                var text = KeyText(path);
                foreach (var v in key.Values)
                {
                    if (v.Delete || skipValues.Contains($"{text}|{v.Name.ToLowerInvariant()}")) continue;
                    if (RowOf(path, v) is { } r) rows.Add(r);
                }
            }
            if (rows.Count == 0) { remaining.Add(key.Path); continue; }
            try
            {
                var machine = rows.Where(r => RegPath.Split(r.Path).Hive == "HKLM").ToList();
                if (machine.Count > 0) c.Registry.Invoke(machine, TweakMode.Apply, c.System.Build, asTrusted: true);
                var user = rows.Where(r => RegPath.Split(r.Path).Hive != "HKLM").ToList();
                if (user.Count > 0) c.Registry.Invoke(user, TweakMode.Apply, c.System.Build);
                if (c.Registry.State(rows, c.System.Build) != TweakState.Optimized) remaining.Add(key.Path);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException)
            {
                c.Log.Write($"Kept by Windows: {path} ({e.Message})");
                c.Log.WriteFile($"reg.reg: kept by Windows: {path} ({e.Message})");
                remaining.Add(key.Path);
            }
        }
        // the rest of the file is in: say which keys are not (the log has every value)
        if (remaining.Count > 0) throw new InvalidOperationException($"reg.exe could not import reg.reg: Windows refused {string.Join(", ", remaining)}");
    }
}
