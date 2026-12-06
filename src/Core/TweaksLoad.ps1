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

$AkariTweaksCacheVersion = 1

# the key: every file under $TweaksRoot and the loader's own files, as 'path|size|ticks' lines, hashed
function Get-AkariTweaksKey([string]$TweaksRoot) {
    $sb = [Text.StringBuilder]::new()
    [void]$sb.Append("v$AkariTweaksCacheVersion`n")
    $files = [Collections.Generic.List[IO.FileInfo]]::new()
    foreach ($f in [IO.DirectoryInfo]::new($TweaksRoot).EnumerateFiles('*', [IO.SearchOption]::AllDirectories)) { $files.Add($f) }
    foreach ($n in 'Loader.ps1', 'TweaksLoad.ps1', 'Registry.ps1') { $files.Add([IO.FileInfo]::new((Join-Path $PSScriptRoot $n))) }
    $files.Sort([Comparison[IO.FileInfo]] { param($a, $b) [string]::CompareOrdinal($a.FullName, $b.FullName) })
    foreach ($f in $files) { if ($f.Exists) { [void]$sb.Append($f.FullName).Append('|').Append($f.Length).Append('|').Append($f.LastWriteTimeUtc.Ticks).Append("`n") } }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { -join @($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($sb.ToString())) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
}

# a value as PowerShell source that makes it again; throws on a type it doesn't know (then nothing is cached)
function ConvertTo-AkariLiteral($Value, [Text.StringBuilder]$Sb) {
    $v = $Value
    if ($null -eq $v) { [void]$Sb.Append('$null'); return }
    if ($v -is [psobject] -and $v.psobject.BaseObject -isnot [Management.Automation.PSCustomObject]) { $v = $v.psobject.BaseObject }
    if ($v -is [scriptblock]) {
        # its text as it was; a new line before the brace only where the last line would swallow it (a comment, a
        # here-string's end)
        $text = $v.ToString()
        $last = $text.Substring($text.LastIndexOf("`n") + 1)
        $end = if ($last.Contains('#') -or $last -match '^\s*[''"]@') { "`n}" } else { '}' }
        [void]$Sb.Append('{').Append($text).Append($end); return
    }
    if ($v -is [string]) {
        # PowerShell also takes the curly single quotes as quotes: such text goes as base64
        if ($v.IndexOfAny([char[]](0x2018, 0x2019, 0x201A, 0x201B)) -ge 0) {
            [void]$Sb.Append("([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('")
            [void]$Sb.Append([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($v))).Append("')))")
        } else { [void]$Sb.Append("'").Append($v.Replace("'", "''")).Append("'") }
        return
    }
    if ($v -is [bool]) { [void]$Sb.Append($(if ($v) { '$true' } else { '$false' })); return }
    if ($v -is [int] -or $v -is [long] -or $v -is [uint32] -or $v -is [uint64] -or $v -is [int16] -or $v -is [uint16] -or $v -is [byte] -or $v -is [sbyte] -or $v -is [decimal]) {
        [void]$Sb.Append('[').Append($v.GetType().FullName).Append(']').Append($v.ToString([Globalization.CultureInfo]::InvariantCulture)); return
    }
    if ($v -is [double] -or $v -is [single]) {
        [void]$Sb.Append('[').Append($v.GetType().FullName).Append("]'").Append($v.ToString('R', [Globalization.CultureInfo]::InvariantCulture)).Append("'"); return
    }
    if ($v -is [Collections.Specialized.OrderedDictionary] -or $v -is [hashtable]) {
        [void]$Sb.Append($(if ($v -is [Collections.Specialized.OrderedDictionary]) { '[ordered]@{' } else { '@{' }))
        # a hashtable's keys sorted (its own order is the buckets': the same file always gives the same text)
        $keys = @($v.Keys)
        if ($v -is [hashtable]) { $keys = @($keys | Sort-Object) }
        foreach ($k in $keys) {
            if ($k -isnot [string]) { throw "a key of type $($k.GetType().FullName)" }
            ConvertTo-AkariLiteral $k $Sb; [void]$Sb.Append('='); ConvertTo-AkariLiteral $v[$k] $Sb; [void]$Sb.Append(";`n")
        }
        [void]$Sb.Append('}'); return
    }
    if ($v -is [Management.Automation.PSCustomObject] -or ($v -is [psobject] -and $v.psobject.BaseObject -is [Management.Automation.PSCustomObject])) {
        [void]$Sb.Append('[pscustomobject][ordered]@{')
        foreach ($p in $v.psobject.Properties) { ConvertTo-AkariLiteral $p.Name $Sb; [void]$Sb.Append('='); ConvertTo-AkariLiteral $p.Value $Sb; [void]$Sb.Append(";`n") }
        [void]$Sb.Append('}'); return
    }
    if ($v -is [array]) {
        # a typed array keeps its type ([hashtable[]] Registry rows, [string[]] Requires, [byte[]])
        $t = $v.GetType().GetElementType()
        if ($t -ne [object]) { [void]$Sb.Append('[').Append($t.FullName).Append('[]]') }
        [void]$Sb.Append('@(')
        $first = $true
        foreach ($x in $v) { if (-not $first) { [void]$Sb.Append(',') }; $first = $false; [void]$Sb.Append('('); ConvertTo-AkariLiteral $x $Sb; [void]$Sb.Append(')') }
        [void]$Sb.Append(')'); return
    }
    throw "a value of type $($v.GetType().FullName)"
}

# objects of one shape (every tweak object has $AkariTweakFields): their set fields only, one hashtable each; read back
# through $Fields (ConvertFrom-AkariCacheObjects)
function ConvertTo-AkariCacheObjects($Objects, [string[]]$Fields, [Text.StringBuilder]$Sb) {
    [void]$Sb.Append("@(`n")
    $first = $true
    foreach ($o in $Objects) {
        $names = @($o.psobject.Properties.Name)
        if (($names -join '|') -ne ($Fields -join '|')) { throw "an object that is not of the cached shape" }
        if (-not $first) { [void]$Sb.Append(",`n") }; $first = $false
        [void]$Sb.Append('@{')
        foreach ($p in $o.psobject.Properties) { if ($null -ne $p.Value) { ConvertTo-AkariLiteral $p.Name $Sb; [void]$Sb.Append('='); ConvertTo-AkariLiteral $p.Value $Sb; [void]$Sb.Append(";`n") } }
        [void]$Sb.Append('}')
    }
    [void]$Sb.Append("`n)")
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

# Get-AkariTweaks' result from the cache, or $null (none, another key, not trusted, broken)
function Read-AkariTweaksCache([string]$Path, [string]$Key) {
    if (-not $Path -or -not [IO.File]::Exists($Path)) { return $null }
    try {
        # the key is the first line: a stale cache is never run
        $r = [IO.StreamReader]::new($Path)
        try { $first = $r.ReadLine() } finally { $r.Dispose() }
        if ($first -ne "# $Key") { return $null }
        if (-not (Test-AkariCacheTrusted $Path)) { return $null }
        $d = & $Path
        if ($d -isnot [hashtable] -or $d.Key -ne $Key) { return $null }
        $ported = @{}
        foreach ($k in $d.Ported.Keys) { $ported[$k] = [string[]]@($d.Ported[$k]) }
        $problems = [Collections.Generic.List[object]]::new()
        foreach ($p in $d.Problems) { $problems.Add([pscustomobject]$p) }
        @{
            Tweaks   = ConvertFrom-AkariCacheObjects $d.Tweaks $d.Fields
            Groups   = ConvertFrom-AkariCacheObjects $d.Groups $d.Fields
            Problems = $problems
            Ported   = $ported
        }
    } catch { $null }
}

# writes Get-AkariTweaks' result to the cache (a file beside it, then moved over it); throws when it can't
function Save-AkariTweaksCache([string]$Path, [string]$Key, $Loaded) {
    $sb = [Text.StringBuilder]::new()
    [void]$sb.Append("# $Key`n# Get-AkariTweaks' result (Core\TweaksLoad.ps1): made again whenever a Tweak file changes`n")
    [void]$sb.Append("@{`nKey = '$Key'`nFields = ")
    ConvertTo-AkariLiteral ([string[]]$AkariTweakFields) $sb
    [void]$sb.Append("`nTweaks = "); ConvertTo-AkariCacheObjects $Loaded.Tweaks $AkariTweakFields $sb
    [void]$sb.Append("`nGroups = "); ConvertTo-AkariCacheObjects $Loaded.Groups $AkariTweakFields $sb
    [void]$sb.Append("`nProblems = @(")
    $first = $true
    foreach ($p in $Loaded.Problems) {
        if (-not $first) { [void]$sb.Append(',') }; $first = $false
        [void]$sb.Append('[ordered]@{File='); ConvertTo-AkariLiteral ([string]$p.File) $sb
        [void]$sb.Append(';Level='); ConvertTo-AkariLiteral ([string]$p.Level) $sb
        [void]$sb.Append(';Message='); ConvertTo-AkariLiteral ([string]$p.Message) $sb; [void]$sb.Append('}')
    }
    [void]$sb.Append(")`nPorted = "); ConvertTo-AkariLiteral $Loaded.Ported $sb
    [void]$sb.Append("`n}`n")
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    $tmp = "$Path.$PID.tmp"
    # UTF-8 with a BOM: 5.1 reads a file without one as ANSI
    [IO.File]::WriteAllText($tmp, $sb.ToString(), [Text.UTF8Encoding]::new($true))
    try {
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
            $key = if ($AkariTweaksCache) { Get-AkariTweaksKey $tree }
            $loaded = if ($key) { Read-AkariTweaksCache $AkariTweaksCache $key }
            $missed = -not $loaded
            if ($missed) { $loaded = Import-AkariTweakTree $tree }
            $toSave = @{ Tweaks = $loaded.Tweaks; Groups = $loaded.Groups; Problems = @($loaded.Problems); Ported = $loaded.Ported }
            $all = [Collections.Generic.List[object]]::new()
            # legacy Add-Tweak files first (adapter), then the one-file tweaks (Akari.ps1's order)
            foreach ($t in @(Import-AkariLegacyTweaks $tree) + @($loaded.Tweaks)) { $all.Add($t) }
            foreach ($p in @(Test-AkariPorted $loaded.Ported $all)) { $loaded.Problems.Add($p) }
            $catalogue = New-AkariCatalogue $all
            # the window's Dwm calls compiled here too (types are the whole process's)
            try { Add-AkariDwmType } catch { Write-ErrLog "The window's Dwm calls were not compiled in the background: $($_.Exception.Message)" }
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
            try { Save-AkariTweaksCache $AkariTweaksCache $key $toSave }
            catch { Write-ErrLog "The Tweaks cache was not written: $($_.Exception.Message)" }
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
