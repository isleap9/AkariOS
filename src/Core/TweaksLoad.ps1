# The Tweaks, loaded faster (plan docs/plans/2026-12-05-startup-speed.md, P1 and P2). Dot-sourced by Loader.ps1.
#
# The cache (P2): Get-AkariTweaks' result saved as PowerShell source at $AkariTweaksCache (Akari.ps1:
# %ProgramData%\Akari\tweaks-cache.ps1; unset = no cache, e.g. in tests), read back while its key still matches:
# every file under Tweaks\ (path, size, write time) and the loader's own files. Running the 600 tweak files took
# ~2.2 s; the cache ~0.6 s. Elevated, it is written Administrators and SYSTEM only, and read only when Administrators or
# SYSTEM own it (it is code an elevated Akari runs).
#
# The background load (P1, the GUI only): Start-AkariTweaksLoad reads the Tweaks, Legacy and the Catalogue in a
# runspace of their own while the window is made; Receive-AkariTweaksLoad waits for them and frees their script blocks
# from that runspace (Reset-AkariBlockBinding), so they run where they are called, as if loaded here.

$AkariTweaksCacheVersion = 2

# The cache is PowerShell source: Get-AkariTweaks loads it by running it, so script blocks come back as blocks.
# Akari.TweaksCacheWriter makes that source (Build) and one value's source (Literal) in C#: writing the 1 MB cache in
# PowerShell took ~4.4 s. Both produce the same text ConvertTo-AkariLiteral did.
$AkariTweaksCacheWriterSource = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Management.Automation;
using System.Text;
using System.Text.RegularExpressions;

namespace Akari
{
    public static class TweaksCacheWriter
    {
        static readonly Regex HereStringEnd = new Regex("^\\s*['\"]@");

        public static string Literal(object value)
        {
            var sb = new StringBuilder();
            WriteLiteral(sb, value);
            return sb.ToString();
        }

        public static string Build(string key, int version, string[] fields, object tweaks, object groups, object problems, object ported)
        {
            var sb = new StringBuilder(1200000);
            sb.Append("# ").Append(key).Append('\n');
            sb.Append("# Get-AkariTweaks' result (Core\\TweaksLoad.ps1): made again whenever a Tweak file changes\n");
            sb.Append("@{\nKey = ");
            WriteLiteral(sb, key);
            sb.Append("\nV = ").Append(version.ToString(CultureInfo.InvariantCulture));
            sb.Append("\nFields = ");
            WriteLiteral(sb, fields);
            sb.Append("\nTweaks = ");
            WriteObjects(sb, tweaks, fields);
            sb.Append("\nGroups = ");
            WriteObjects(sb, groups, fields);
            sb.Append("\nProblems = @(");
            bool first = true;
            foreach (object p in (IEnumerable)problems)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("[ordered]@{File=");
                WriteLiteral(sb, Prop(p, "File"));
                sb.Append(";Level=");
                WriteLiteral(sb, Prop(p, "Level"));
                sb.Append(";Message=");
                WriteLiteral(sb, Prop(p, "Message"));
                sb.Append('}');
            }
            sb.Append(")\nPorted = ");
            WriteLiteral(sb, ported);
            sb.Append("\n}\n");
            return sb.ToString();
        }

        static object Prop(object o, string name)
        {
            if (o == null) return null;
            PSPropertyInfo p = PSObject.AsPSObject(o).Properties[name];
            return p == null ? null : p.Value;
        }

        static object Unwrap(object v)
        {
            PSObject ps = v as PSObject;
            if (ps != null && ps.BaseObject != null && !(ps.BaseObject is PSCustomObject)) return ps.BaseObject;
            return v;
        }

        static void WriteObjects(StringBuilder sb, object objects, string[] fields)
        {
            sb.Append("@(\n");
            bool first = true;
            foreach (object o in (IEnumerable)objects)
            {
                var names = new List<string>();
                foreach (PSPropertyInfo p in PSObject.AsPSObject(o).Properties) names.Add(p.Name);
                if (names.Count != fields.Length) throw new InvalidOperationException("an object that is not of the cached shape");
                for (int i = 0; i < fields.Length; i++)
                {
                    if (names[i] != fields[i]) throw new InvalidOperationException("an object that is not of the cached shape");
                }
                if (!first) sb.Append(",\n");
                first = false;
                sb.Append("@{");
                foreach (PSPropertyInfo p in PSObject.AsPSObject(o).Properties)
                {
                    if (p.Value == null) continue;
                    WriteLiteral(sb, p.Name);
                    sb.Append('=');
                    WriteLiteral(sb, p.Value);
                    sb.Append(";\n");
                }
                sb.Append('}');
            }
            sb.Append("\n)");
        }

        static void WriteLiteral(StringBuilder sb, object value)
        {
            object v = Unwrap(value);
            if (v == null) { sb.Append("$null"); return; }
            ScriptBlock block = v as ScriptBlock;
            if (block != null)
            {
                // its text as it was; a new line before the brace only where the last line would swallow it (a
                // comment, a here-string's end)
                string text = block.ToString();
                int nl = text.LastIndexOf('\n');
                string last = nl >= 0 ? text.Substring(nl + 1) : text;
                string end = (last.IndexOf('#') >= 0 || HereStringEnd.IsMatch(last)) ? "\n}" : "}";
                sb.Append('{').Append(text).Append(end);
                return;
            }
            string s = v as string;
            if (s != null)
            {
                // PowerShell also takes the curly single quotes as quotes: such text goes as base64
                if (s.IndexOfAny(new char[] { (char)0x2018, (char)0x2019, (char)0x201A, (char)0x201B }) >= 0)
                {
                    sb.Append("([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('");
                    sb.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(s)));
                    sb.Append("')))");
                }
                else
                {
                    sb.Append('\'').Append(s.Replace("'", "''")).Append('\'');
                }
                return;
            }
            if (v is bool) { sb.Append((bool)v ? "$true" : "$false"); return; }
            if (v is int || v is long || v is uint || v is ulong || v is short || v is ushort || v is byte || v is sbyte || v is decimal)
            {
                sb.Append('[').Append(v.GetType().FullName).Append(']').Append(((IFormattable)v).ToString(null, CultureInfo.InvariantCulture));
                return;
            }
            if (v is double || v is float)
            {
                sb.Append('[').Append(v.GetType().FullName).Append("]'").Append(((IFormattable)v).ToString("R", CultureInfo.InvariantCulture)).Append('\'');
                return;
            }
            IDictionary dict = v as IDictionary;
            if (dict != null)
            {
                bool ordered = v is System.Collections.Specialized.OrderedDictionary;
                sb.Append(ordered ? "[ordered]@{" : "@{");
                var keys = new List<object>();
                foreach (object k in dict.Keys) keys.Add(k);
                // a hashtable's keys sorted (its own order is the buckets': the same file always gives the same text)
                if (!ordered)
                {
                    keys.Sort(delegate(object a, object b)
                    {
                        return string.Compare(Convert.ToString(a, CultureInfo.InvariantCulture), Convert.ToString(b, CultureInfo.InvariantCulture), StringComparison.CurrentCultureIgnoreCase);
                    });
                }
                foreach (object k in keys)
                {
                    string ks = k as string;
                    if (ks == null) throw new NotSupportedException("a key of type " + (k == null ? "null" : k.GetType().FullName));
                    WriteLiteral(sb, ks);
                    sb.Append('=');
                    WriteLiteral(sb, dict[k]);
                    sb.Append(";\n");
                }
                sb.Append('}');
                return;
            }
            PSObject ps = v as PSObject;
            bool custom = v is PSCustomObject || (ps != null && ps.BaseObject is PSCustomObject);
            if (custom)
            {
                sb.Append("[pscustomobject][ordered]@{");
                foreach (PSPropertyInfo p in PSObject.AsPSObject(v).Properties)
                {
                    WriteLiteral(sb, p.Name);
                    sb.Append('=');
                    WriteLiteral(sb, p.Value);
                    sb.Append(";\n");
                }
                sb.Append('}');
                return;
            }
            Array arr = v as Array;
            if (arr != null)
            {
                // a typed array keeps its type ([hashtable[]] Registry rows, [string[]] Requires, [byte[]])
                Type t = v.GetType().GetElementType();
                if (t != null && t != typeof(object)) sb.Append('[').Append(t.FullName).Append("[]]");
                sb.Append("@(");
                bool first = true;
                foreach (object x in arr)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('(');
                    WriteLiteral(sb, x);
                    sb.Append(')');
                }
                sb.Append(')');
                return;
            }
            throw new NotSupportedException("a value of type " + v.GetType().FullName);
        }
    }
}
'@

function Add-AkariTweaksCacheWriter {
    if (-not ('Akari.TweaksCacheWriter' -as [type])) { Add-Type -TypeDefinition $AkariTweaksCacheWriterSource -Language CSharp }
}

# the key: every file under $TweaksRoot and the loader's own files, by content (so an update that unpacks the same
# files with new write times still hits the cache), as 'fullpath|size|sha256' lines hashed
function Get-AkariTweaksKey([string]$TweaksRoot) {
    $sb = [Text.StringBuilder]::new()
    [void]$sb.Append("v$AkariTweaksCacheVersion`n")
    $files = [Collections.Generic.List[IO.FileInfo]]::new()
    foreach ($f in [IO.DirectoryInfo]::new($TweaksRoot).EnumerateFiles('*', [IO.SearchOption]::AllDirectories)) { $files.Add($f) }
    foreach ($n in 'Loader.ps1', 'TweaksLoad.ps1', 'Registry.ps1') { $files.Add([IO.FileInfo]::new((Join-Path $PSScriptRoot $n))) }
    $files.Sort([Comparison[IO.FileInfo]] { param($a, $b) [string]::CompareOrdinal($a.FullName, $b.FullName) })
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($f in $files) {
            if (-not $f.Exists) { continue }
            try {
                $fs = [IO.File]::OpenRead($f.FullName)
                try { $sha.Initialize(); $h = $sha.ComputeHash($fs) } finally { $fs.Dispose() }
                $hx = [BitConverter]::ToString($h).Replace('-', '').ToLowerInvariant()
            } catch { $hx = 'unreadable' }
            [void]$sb.Append($f.FullName).Append('|').Append($f.Length).Append('|').Append($hx).Append("`n")
        }
        $sha.Initialize()
        $all = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($sb.ToString()))
        [BitConverter]::ToString($all).Replace('-', '').ToLowerInvariant()
    } finally { $sha.Dispose() }
}

# the loader's own code (Loader / TweaksLoad / Registry), hashed by content: the per-file cache of a Tweak belongs to
# the loader that normalized it, so a cache made by another loader is never reused file by file
function Get-AkariTweaksLoaderKey {
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $sb = [Text.StringBuilder]::new()
        foreach ($n in 'Loader.ps1', 'TweaksLoad.ps1', 'Registry.ps1') {
            $p = Join-Path $PSScriptRoot $n
            [void]$sb.Append($n).Append('|')
            if ([IO.File]::Exists($p)) {
                $fs = [IO.File]::OpenRead($p)
                try { $sha.Initialize(); $h = $sha.ComputeHash($fs) } finally { $fs.Dispose() }
                [void]$sb.Append([BitConverter]::ToString($h))
            }
            [void]$sb.Append("`n")
        }
        $sha.Initialize()
        [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($sb.ToString()))).Replace('-', '').ToLowerInvariant()
    } finally { $sha.Dispose() }
}

# SHA-256 of the content of the Tweaks' source files $Files: @{ full path = @{ Rel = path under Tweaks; Hash = hex } }
function Get-AkariTweaksFileHashes([string]$TweaksRoot, [string[]]$Files) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $map = @{}
    try {
        $root = $TweaksRoot.TrimEnd('\') + '\'
        foreach ($f in $Files) {
            try {
                $fs = [IO.File]::OpenRead($f)
                try { $sha.Initialize(); $h = $sha.ComputeHash($fs) } finally { $fs.Dispose() }
                $rel = if ($f.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { $f.Substring($root.Length) } else { $f }
                $map[$f] = @{ Rel = $rel; Hash = [BitConverter]::ToString($h).Replace('-', '').ToLowerInvariant() }
            } catch { }
        }
    } finally { $sha.Dispose() }
    $map
}

function ConvertFrom-AkariCacheObjects($Rows, [string[]]$Fields) {
    $list = [Collections.Generic.List[object]]::new()
    foreach ($h in $Rows) {
        $o = [ordered]@{}
        foreach ($f in $Fields) { $o[$f] = $h[$f] }
        $list.Add([pscustomobject]$o)
    }
    , $list
}

function Test-AkariElevated { ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator') }

# whether a cache file may run here: always when not elevated (its code gets no more than this process has), else only
# owned by Administrators or SYSTEM (a file a user could have written is never run elevated)
function Test-AkariCacheTrusted([string]$Path) {
    if (-not (Test-AkariElevated)) { return $true }
    try { [IO.File]::GetAccessControl($Path).GetOwner([Security.Principal.SecurityIdentifier]).Value -in 'S-1-5-32-544', 'S-1-5-18' }
    catch { $false }
}

# the cache file run and decoded, with its key: $null when absent, another version, not trusted or broken. With
# -AnyKey a stale cache (from an earlier key) is read too, for Resolve-AkariTweaks' incremental load.
function Read-AkariTweaksCacheData([string]$Path, [string]$Key, [switch]$AnyKey) {
    if (-not $Path -or -not [IO.File]::Exists($Path)) { return $null }
    try {
        if (-not $AnyKey) {
            # the key is the first line: a stale cache is never run
            $r = [IO.StreamReader]::new($Path)
            try { $first = $r.ReadLine() } finally { $r.Dispose() }
            if ($first -ne "# $Key") { return $null }
        }
        if (-not (Test-AkariCacheTrusted $Path)) { return $null }
        $d = & $Path
        if ($d -isnot [hashtable] -or $d.V -ne $AkariTweaksCacheVersion) { return $null }
        if ($d.Key -isnot [string] -or -not $d.Key) { return $null }
        if (-not $AnyKey -and $d.Key -ne $Key) { return $null }
        if (($d.Fields -join '|') -ne ($AkariTweakFields -join '|')) { return $null }
        $ported = @{}
        foreach ($k in $d.Ported.Keys) { $ported[$k] = [string[]]@($d.Ported[$k]) }
        $problems = [Collections.Generic.List[object]]::new()
        foreach ($p in $d.Problems) { $problems.Add([pscustomobject]$p) }
        @{
            Key      = [string]$d.Key
            Tweaks   = ConvertFrom-AkariCacheObjects $d.Tweaks $d.Fields
            Groups   = ConvertFrom-AkariCacheObjects $d.Groups $d.Fields
            Problems = $problems
            Ported   = $ported
        }
    } catch { $null }
}

# Get-AkariTweaks' result from the cache, or $null (none, another key, not trusted, broken)
function Read-AkariTweaksCache([string]$Path, [string]$Key) {
    $d = Read-AkariTweaksCacheData $Path $Key
    if (-not $d) { return $null }
    @{ Tweaks = $d.Tweaks; Groups = $d.Groups; Problems = $d.Problems; Ported = $d.Ported }
}

# writes a cache file through a temp file beside it, UTF-8 with a BOM (5.1 reads a file without one as ANSI);
# elevated, owned by Administrators, Administrators and SYSTEM only. Throws when it can't.
function Write-AkariCacheFile([string]$Path, [string]$Text) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    $tmp = "$Path.$PID.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        [IO.File]::WriteAllText($tmp, $Text, [Text.UTF8Encoding]::new($true))
        if (Test-AkariElevated) {
            $acl = [IO.File]::GetAccessControl($tmp)
            $acl.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
            $acl.SetAccessRuleProtection($true, $false)
            foreach ($r in @($acl.Access)) { [void]$acl.RemoveAccessRule($r) }
            foreach ($sid in 'S-1-5-32-544', 'S-1-5-18') {
                $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new($sid), 'FullControl', 'Allow'))
            }
            [IO.File]::SetAccessControl($tmp, $acl)
        }
        if ([IO.File]::Exists($Path)) { [IO.File]::Delete($Path) }
        [IO.File]::Move($tmp, $Path)
    } finally { if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) } }
}

# writes Get-AkariTweaks' result to the cache; throws when it can't
function Save-AkariTweaksCache([string]$Path, [string]$Key, $Loaded) {
    Add-AkariTweaksCacheWriter
    $text = [Akari.TweaksCacheWriter]::Build($Key, $AkariTweaksCacheVersion, [string[]]$AkariTweakFields, $Loaded.Tweaks, $Loaded.Groups, $Loaded.Problems, $Loaded.Ported)
    Write-AkariCacheFile $Path $text
}

# the per-file content hashes the incremental load needs, beside the cache: first line "# <the cache's key>", then
# "# loader <loader key>", then "<sha256><tab><path under Tweaks>" lines
function Save-AkariTweaksFileHashes([string]$Path, [string]$Key, $Hashes) {
    if (-not $Hashes) { return }
    $items = [Collections.Generic.List[object]]::new()
    foreach ($h in $Hashes.Values) { $items.Add($h) }
    $items.Sort([Comparison[object]] { param($a, $b) [string]::CompareOrdinal($a.Rel, $b.Rel) })
    $sb = [Text.StringBuilder]::new()
    [void]$sb.Append("# $Key`n# loader $(Get-AkariTweaksLoaderKey)`n")
    foreach ($h in $items) { [void]$sb.Append($h.Hash).Append("`t").Append($h.Rel).Append("`n") }
    Write-AkariCacheFile "$Path.hashes" $sb.ToString()
}

# that hashes file for the cache at $Path, or $null (none, another key, another loader, not trusted, broken)
function Read-AkariTweaksFileHashes([string]$Path, [string]$Key) {
    $hp = "$Path.hashes"
    if (-not [IO.File]::Exists($hp)) { return $null }
    try {
        if (-not (Test-AkariCacheTrusted $hp)) { return $null }
        $lines = [IO.File]::ReadAllLines($hp)
        if ($lines.Length -lt 2 -or $lines[0] -ne "# $Key" -or $lines[1] -ne "# loader $(Get-AkariTweaksLoaderKey)") { return $null }
        $map = @{}
        for ($i = 2; $i -lt $lines.Length; $i++) {
            $l = $lines[$i]
            if (-not $l) { continue }
            $t = $l.IndexOf("`t")
            if ($t -le 0) { return $null }
            $hash = $l.Substring(0, $t); $rel = $l.Substring($t + 1)
            if (-not $rel -or $hash -notmatch '^[0-9a-f]{64}$') { return $null }
            $map[$rel] = $hash
        }
        $map
    } catch { $null }
}

# the load Get-AkariTweaks and the background load share: the cache when its key matches; else the cached files whose
# content didn't change (from the older cache and its per-file hashes) and a fresh read of the changed ones, else the
# tree. @{ Loaded; Key; Hashes; Save } (Save = the cache needs writing; Key empty = no cache path)
function Resolve-AkariTweaks([string]$TweaksRoot, [string]$CachePath) {
    if (-not $CachePath) { return @{ Loaded = Import-AkariTweakTree $TweaksRoot; Key = ''; Hashes = $null; Save = $false } }
    $key = Get-AkariTweaksKey $TweaksRoot
    $hit = Read-AkariTweaksCache $CachePath $key
    if ($hit) { return @{ Loaded = $hit; Key = $key; Hashes = $null; Save = $false } }
    $files = @(Get-AkariTweakFiles $TweaksRoot)
    $hashes = Get-AkariTweaksFileHashes $TweaksRoot $files
    $reuse = $null
    $old = Read-AkariTweaksCacheData $CachePath '' -AnyKey
    if ($old) {
        $saved = Read-AkariTweaksFileHashes $CachePath $old.Key
        if ($saved) {
            # the cached result's own objects by source file: one-file Tweaks and Groups (a Group's Entries are
            # made again by Import-AkariTweakTree from the Group); a file that failed or clashed isn't among them
            # and is read again
            $bySource = @{}
            foreach ($g in $old.Groups) { if ($g.Source) { $bySource[$g.Source] = $g } }
            foreach ($t in $old.Tweaks) { if ($t.Source -and -not $t.Group) { $bySource[$t.Source] = $t } }
            $reuse = @{}
            foreach ($f in $files) {
                $h = $hashes[$f]
                if (-not $h) { continue }
                $oldHash = $saved[$h.Rel]
                if ($oldHash -and $oldHash -eq $h.Hash -and $bySource.ContainsKey($f)) {
                    $o = $bySource[$f]
                    if ($o.Source -ne $f) { $o.Source = $f }
                    $reuse[$f] = $o
                }
            }
        }
    }
    $loaded = Import-AkariTweakTree $TweaksRoot $reuse $files
    @{ Loaded = $loaded; Key = $key; Hashes = $hashes; Save = $true }
}

# the window's DWM and window-style calls (UI\Shell.ps1: Mica, the dark title bar, the caption buttons)
function Add-AkariDwmType {
    if ('Akari.Dwm' -as [type]) { return }
    Add-Type -MemberDefinition @'
[DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, [Out] int[] val, int size);
[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd, int index);
[DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hwnd, int index, int value);
'@ -Name Dwm -Namespace Akari
}

# the Dashboard's live numbers and the liquid gauge (UI\Dashboard.cs, UI\LiquidGauge.cs), one compile
function Add-AkariDashType([string]$UiDir) {
    if ('Akari.LiquidGauge' -as [type]) { return }
    Add-Type -Path "$UiDir\Dashboard.cs", "$UiDir\LiquidGauge.cs" -ReferencedAssemblies PresentationFramework, PresentationCore, WindowsBase, System.Xaml -ErrorAction Stop
}

# ---- the background load (the GUI): the Tweaks, Legacy, Ported's Problems and the Catalogue in a runspace of their own
# The result is handed over (Done set) as soon as it is ready, its blocks already freed; only then a missed cache is
# written (~3 s) and the files unblocked, while the window opens.
function Start-AkariTweaksLoad([string]$Root) {
    $rs = [runspacefactory]::CreateRunspace()
    $rs.Open()
    $shared = [hashtable]::Synchronized(@{})
    $done = [Threading.ManualResetEventSlim]::new($false)
    $rs.SessionStateProxy.SetVariable('AkariTweaksCache', $AkariTweaksCache)
    $rs.SessionStateProxy.SetVariable('AkariLogFile', $AkariLogFile)
    $rs.SessionStateProxy.SetVariable('AkariRoot', $Root)
    $rs.SessionStateProxy.SetVariable('AkariLoadShared', $shared)
    $rs.SessionStateProxy.SetVariable('AkariLoadDone', $done)
    $ps = [powershell]::Create()
    $ps.Runspace = $rs
    [void]$ps.AddScript({
        try {
            foreach ($f in 'Log', 'Registry', 'Loader', 'Legacy', 'System') { . "$AkariRoot\Core\$f.ps1" }
            . "$AkariRoot\UI\Catalogue.ps1"
            # Get-AkariTweaks' steps, the cache written last (below)
            $tree = (Resolve-Path "$AkariRoot\Tweaks").ProviderPath
            $resolved = Resolve-AkariTweaks $tree $AkariTweaksCache
            $loaded = $resolved.Loaded
            $key = $resolved.Key
            $hashes = $resolved.Hashes
            $missed = $resolved.Save
            $toSave = @{ Tweaks = $loaded.Tweaks; Groups = $loaded.Groups; Problems = @($loaded.Problems); Ported = $loaded.Ported }
            $all = [Collections.Generic.List[object]]::new()
            # legacy Add-Tweak files first (adapter), then the one-file tweaks (Akari.ps1's order)
            foreach ($t in @(Import-AkariLegacyTweaks $tree) + @($loaded.Tweaks)) { $all.Add($t) }
            foreach ($p in @(Test-AkariPorted $loaded.Ported $all)) { $loaded.Problems.Add($p) }
            $catalogue = New-AkariCatalogue $all
            # the window's Dwm calls compiled here too (types are the whole process's)
            try { Add-AkariDwmType } catch { Write-ErrLog "The window's Dwm calls were not compiled in the background: $($_.Exception.Message)" }
            try { Add-AkariDashType "$AkariRoot\UI" } catch { Write-ErrLog "The Dashboard's types were not compiled in the background: $($_.Exception.Message)" }
            # freed here: an unbound block binds to the runspace that runs it, and the main thread then changes nothing
            # the cache write below reads
            foreach ($t in $all) { Reset-AkariBlockBinding $t }
            foreach ($g in $loaded.Groups) { Reset-AkariBlockBinding $g }
            $AkariLoadShared.Result = @{ Loaded = $loaded; All = $all; Catalogue = $catalogue }
        } catch {
            $AkariLoadShared.Error = "$($_.Exception.Message)"
        } finally { $AkariLoadDone.Set() }
        if (-not $AkariLoadShared.Result) { return }
        if ($missed -and $key) {
            try {
                Save-AkariTweaksCache $AkariTweaksCache $key $toSave
                Save-AkariTweaksFileHashes $AkariTweaksCache $key $hashes
            } catch { Write-ErrLog "The Tweaks cache was not written: $($_.Exception.Message)" }
        }
        # the 'downloaded from the internet' marks removed so Windows never nags about these files
        try {
            Get-ChildItem $AkariRoot -Filter *.ps1 -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue
            foreach ($sub in 'Tweaks', 'UI', 'OneClick') { Get-ChildItem "$AkariRoot\$sub" -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue }
        } catch { }
    })
    @{ Ps = $ps; Rs = $rs; Shared = $shared; Done = $done; Handle = $ps.BeginInvoke() }
}

# waits for Start-AkariTweaksLoad's result: @{ Loaded; All; Catalogue }, or $null when it failed (the caller loads them
# here then; the error goes to akari.log). The runspace goes on (the cache, Unblock) and is disposed when it ends
# (Wait-AkariTweaksLoad, or with the process).
function Receive-AkariTweaksLoad($Job) {
    if (-not $Job) { return $null }
    try {
        while (-not $Job.Done.Wait(25)) { if ($Job.Handle.IsCompleted) { break } }
        if ($Job.Shared.Error) { Write-ErrLog "Loading the Tweaks in the background failed: $($Job.Shared.Error)" }
        $r = $Job.Shared.Result
        if (-not $r) { Wait-AkariTweaksLoad $Job; return $null }
        $r
    } catch {
        Write-ErrLog "Loading the Tweaks in the background failed: $($_.Exception.Message)"
        $null
    }
}

# waits for the whole background load (its cache write and Unblock too), logs its errors and disposes it
function Wait-AkariTweaksLoad($Job) {
    if (-not $Job -or $Job.Disposed) { return }
    try {
        [void]$Job.Ps.EndInvoke($Job.Handle)
        foreach ($e in @($Job.Ps.Streams.Error)) { Write-ErrLog "Loading the Tweaks in the background: $e" }
    } catch { Write-ErrLog "Loading the Tweaks in the background: $($_.Exception.Message)" }
    finally { $Job.Ps.Dispose(); $Job.Rs.Dispose(); $Job.Done.Dispose(); $Job.Disposed = $true }
}

# a script block made in another runspace runs in that runspace's session state; its AST's copy runs where it is
# called. Every block of a Tweak object is swapped for that copy: its properties', and those inside a property's
# hashtable, list, or a list's hashtables (Actions' Block). Loops, not recursion: walking every registry row through
# a function call took ~2.3 s.
function Reset-AkariBlockBinding($Value) {
    if ($null -eq $Value) { return }
    foreach ($p in $Value.psobject.Properties) {
        $x = $p.Value
        if ($null -eq $x -or $x -is [string]) { continue }
        if ($x -is [scriptblock]) { $p.Value = $x.Ast.GetScriptBlock(); continue }
        if ($x -is [Collections.IDictionary]) {
            foreach ($k in @($x.Keys)) { if ($x[$k] -is [scriptblock]) { $x[$k] = $x[$k].Ast.GetScriptBlock() } }
            continue
        }
        if ($x -is [Collections.IList]) {
            for ($i = 0; $i -lt $x.Count; $i++) {
                $e = $x[$i]
                if ($e -is [scriptblock]) { $x[$i] = $e.Ast.GetScriptBlock() }
                elseif ($e -is [Collections.IDictionary]) {
                    foreach ($k in @($e.Keys)) { if ($e[$k] -is [scriptblock]) { $e[$k] = $e[$k].Ast.GetScriptBlock() } }
                }
            }
        }
    }
}
