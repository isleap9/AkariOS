# Loader: reads one-file tweaks (Tweaks\<Section>\<Category>\*.ps1, each returning a hashtable)
# into normalized tweak objects, and reports files that break the rules in docs\PLAN.md section 7.

# the cache and the background load (Get-AkariTweaks, the GUI's launch)
. "$PSScriptRoot\TweaksLoad.ps1"

$AkariTweakFields = 'Id', 'Name', 'Description', 'Section', 'Category', 'Kind', 'Risk', 'Button', 'Confirm', 'Reboot', 'SafeMode',
    'Requires', 'Registry', 'Choices', 'Recommended', 'Default', 'Editable', 'Apply', 'Revert', 'Detect', 'Check', 'Actions', 'Source', 'Legacy',
    'EntryKind', 'Entries', 'KeepNames', 'Group', 'Package', 'Keep', 'Winget', 'WingetSource', 'Before', 'After', 'AppType', 'StoreId', 'Explorer', 'AkariOS', 'Restarts', 'Guided', 'Prepare', 'Value', 'RemoveWith'
# Requires values the engine knows (Core\System.ps1 Test-AkariRequirement): unmet = hidden in Guided, Skipped in a Run
$AkariRequirements = 'Win10', 'Win11', 'Win11-24H2', 'Win11-26H2', 'Laptop', 'Desktop', 'Home', 'Pro', 'NVIDIA', 'AMD', 'Intel'
# data-list Group handlers the engine knows (ADR 0002). Rows: the Entries are the data file's rows (every row is a
# Tweak); otherwise the Entries are what is on this PC (read live by the GUI), the rows only name and rate them.
# Apply / Detect: script text, {0} = the quoted Entry name, {1} = the quoted row StoreId (engine functions in
# Core\Appx.ps1 and Core\Winget.ps1). Reboot: doing it needs a restart.
$AkariEntryKinds = @{
    AppxRemove       = @{ Rows = $true; Button = 'Remove'; Reboot = $false; Apply = 'Remove-AkariAppx {0}'; Detect = '-not (Test-AkariAppxInstalled {0})' }
    CapabilityRemove = @{ Rows = $false; Button = 'Remove'; Reboot = $true; Apply = 'Remove-AkariCapability {0}'; Detect = '-not (Test-AkariCapabilityInstalled {0})' }
    FeatureDisable   = @{ Rows = $false; Button = 'Remove'; Reboot = $true; Apply = 'Disable-AkariFeature {0}'; Detect = '-not (Test-AkariFeatureEnabled {0})' }
    # a Store app the debloat removed, downloaded again from the Microsoft Store through winget
    StoreInstall     = @{ Rows = $true; Button = 'Install'; Reboot = $false; Apply = "Install-AkariWingetPackage {1} 'msstore'"; Detect = 'Test-AkariAppxInstalled {0}' }
}

# turns a tweak hashtable into the object every other part of Akari uses
function ConvertTo-AkariTweak([hashtable]$h, [string]$Source, [bool]$Legacy) {
    $o = [ordered]@{}
    foreach ($f in $AkariTweakFields) { $o[$f] = $h[$f] }
    if (-not $o.Kind) { $o.Kind = 'Toggle' }
    if (-not $o.Button) { $o.Button = 'Run' }
    $o.Reboot = [bool]$o.Reboot
    $o.SafeMode = [bool]$o.SafeMode
    $o.Editable = [bool]$o.Editable
    if ($null -ne $o.Registry) { $o.Registry = [hashtable[]]@($o.Registry) }
    $o.Keep = [bool]$o.Keep
    $o.Explorer = [bool]$o.Explorer
    $o.AkariOS = [bool]$o.AkariOS
    $o.Restarts = [bool]$o.Restarts
    # shown in Guided too unless the file says Guided = $false (Optimize > Advanced only, ADR 0005)
    $o.Guided = ($h['Guided'] -ne $false)
    if ($null -ne $o.Requires) { $o.Requires = [string[]]@($o.Requires) }
    $o.Source = $Source
    $o.Legacy = $Legacy
    [pscustomobject]$o
}

# the data file row that names $Name (a row Name may have wildcards: 'Hello.Face.*'); for a capability, its name
# before the version counts too ('App.StepsRecorder~~~~0.0.1.0' -> row 'App.StepsRecorder')
function Get-AkariEntryRow($Group, [string]$Name) {
    $base = if ($Group.EntryKind -eq 'CapabilityRemove') { ($Name -split '~')[0] } else { $Name }
    # foreach, not Where-Object: the loader asks this for every row of every Group (pipelines made it ~0.5 s)
    foreach ($r in $Group.Entries) { if ($Name -like $r.Name -or $base -like $r.Name) { return $r } }
}

# one Entry of a data-list Group: id '<group-id>/<name>', an Action that does the Group's job (remove, install),
# Detect = already done. $Row: a data file row, or only @{ Name } (something on this PC the data file doesn't list:
# named after itself, Risk Caution). Keep: the row says so, or the name matches one of the Group's KeepNames
# (FR33THY's keep-list); a kept item with no Risk of its own is Advanced.
function New-AkariEntry($Group, [hashtable]$Row) {
    $k = $AkariEntryKinds[[string]$Group.EntryKind]
    if (-not $k) { throw "unknown EntryKind '$($Group.EntryKind)'" }
    $name = [string]$Row.Name
    # a row with its own Display keeps its own fields: the data file's row is looked up only without one (the
    # loader's rows all have it; looking each one up against every row took ~0.2 s)
    $known = if (-not $Row.Display) { Get-AkariEntryRow $Group $name }
    if ($known) { foreach ($f in 'Display', 'Description', 'Risk', 'Keep', 'StoreId') { if ($null -eq $Row[$f]) { $Row[$f] = $known[$f] } } }
    $keep = [bool]$Row.Keep
    if (-not $keep) { foreach ($p in $Group.KeepNames) { if ($p -and $name -like $p) { $keep = $true; break } } }
    $risk = if ($Row.Risk) { $Row.Risk } elseif ($keep) { 'Advanced' } else { 'Caution' }
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $h = @{
        Id = "$($Group.Id)/$name"; Name = $(if ($Row.Display) { $Row.Display } else { $name }); Description = $Row.Description
        Section = $Group.Section; Category = $Group.Category; Kind = 'Action'; Button = $k.Button; Reboot = $k.Reboot
        Risk = $risk; Keep = $keep; Group = $Group.Id; Package = $name; StoreId = $Row.StoreId; AppType = $Group.AppType; EntryKind = [string]$Group.EntryKind
        Apply = [scriptblock]::Create(($k.Apply -f (& $q $name), (& $q $Row.StoreId)))
        Detect = [scriptblock]::Create(($k.Detect -f (& $q $name), (& $q $Row.StoreId)))
    }
    ConvertTo-AkariTweak $h $Group.Source $false
}

# an Entry id ('<group-id>/<name>') that is not a loaded Tweak (an installed app or a feature): built from the name.
# $null when no Group owns the id.
function Resolve-AkariEntry($Groups, [string]$Id) {
    $g = @($Groups | Where-Object { $Id.StartsWith("$($_.Id)/") }) | Select-Object -First 1
    if (-not $g -or $Id.Length -le $g.Id.Length + 1) { return $null }
    New-AkariEntry $g @{ Name = $Id.Substring($g.Id.Length + 1) }
}

# throws "<relative path>: <reason>" when the file breaks a rule
function Import-AkariTweakFile([string]$Path, [string]$TweaksRoot) {
    $rel = $Path
    if ($TweaksRoot -and $Path.StartsWith($TweaksRoot)) { $rel = $Path.Substring($TweaksRoot.Length).TrimStart('\') }
    $h = & $Path
    if ($h -isnot [hashtable]) { throw "${rel}: the file must return one hashtable" }
    foreach ($f in 'Id', 'Name', 'Description', 'Section', 'Category', 'Risk') {
        if (-not $h[$f]) { throw "${rel}: missing $f" }
    }
    if ($h.Id -cnotmatch '^[a-z0-9]+(-[a-z0-9]+)*$') { throw "${rel}: Id '$($h.Id)' must be kebab-case" }
    if ($h.Risk -notin 'Safe', 'Caution', 'Advanced') { throw "${rel}: Risk must be Safe, Caution or Advanced" }
    if ($h.Kind -eq 'Group') {
        # only data-list Groups so far: rows the engine turns into Tweaks (or uses to name what it finds on the PC)
        if (-not $h.EntryKind -or -not $AkariEntryKinds.ContainsKey([string]$h.EntryKind)) {
            throw "${rel}: a Group needs an EntryKind ($(($AkariEntryKinds.Keys | Sort-Object) -join ', '))"
        }
        if (-not $h.Entries) { throw "${rel}: a Group needs Entries" }
        foreach ($r in $h.Entries) {
            if ($r -isnot [hashtable] -or -not $r.Name) { throw "${rel}: every Entry needs a Name" }
            if ($r.Risk -and $r.Risk -notin 'Safe', 'Caution', 'Advanced') { throw "${rel}: Entry '$($r.Name)': Risk must be Safe, Caution or Advanced" }
            if ($h.EntryKind -eq 'StoreInstall' -and "$($r.StoreId)" -notmatch '^[A-Z0-9]+$') { throw "${rel}: Entry '$($r.Name)': StoreId must be a Microsoft Store product id" }
        }
    } elseif ($h.Kind -and $h.Kind -notin 'Toggle', 'Choice', 'Action') { throw "${rel}: Kind must be Toggle, Choice, Action or Group" }
    foreach ($r in @($h.Requires)) {
        if ($r -and $r -notin $AkariRequirements) { throw "${rel}: Requires '$r' is not one of $($AkariRequirements -join ', ')" }
    }
    # string work, not Split-Path: this runs for every file (the cmdlets took ~0.4 ms each)
    $parent = [IO.Path]::GetDirectoryName($Path)
    $catDir = [IO.Path]::GetFileName($parent)
    $secDir = [IO.Path]::GetFileName([IO.Path]::GetDirectoryName($parent))
    if ($catDir -ne $h.Category -or $secDir -ne $h.Section) {
        throw "${rel}: Section/Category '$($h.Section)/$($h.Category)' must match the folder '$secDir/$catDir'"
    }
    $t = ConvertTo-AkariTweak $h $Path $false
    # Prepare: runs in normal mode before the restart into Safe Mode (Core\Runner.ps1 Invoke-AkariPrepare)
    if ($t.Value -and $t.Kind -ne 'Choice') { throw "${rel}: Value is only for a Choice" }
    if ($t.Prepare -and -not $t.SafeMode) { throw "${rel}: Prepare is only for a SafeMode Tweak (it runs before the restart into Safe Mode)" }
    switch ($t.Kind) {
        'Toggle' {
            if (-not $t.Registry -and -not ($t.Apply -and $t.Revert)) { throw "${rel}: a Toggle needs Registry, or both Apply and Revert" }
            # After on a Toggle: a step after its Registry rows, run on Apply and on Revert ($AkariMode)
            if ($t.After -and -not $t.Registry) { throw "${rel}: After on a Toggle needs Registry (Apply / Revert blocks do the whole job)" }
            foreach ($e in $t.Registry) {
                if (-not $e.ContainsKey('Name')) {
                    # a key row (Core\Registry.ps1 Test-AkariKeyRow): the whole key exists ('Key') or is deleted ($null)
                    foreach ($k in 'Path', 'Value', 'Default') { if (-not $e.ContainsKey($k)) { throw "${rel}: key row is missing $k" } }
                    # Default may be a per-OS map (@{ Win10 = $null; Win11 = 'Key' }), like a value row's
                    $defs = if ($e.Default -is [hashtable]) { @($e.Default.Values) } else { , $e.Default }
                    foreach ($x in @(, $e.Value) + $defs) {
                        if ($null -ne $x -and "$x" -ne 'Key') { throw "${rel}: key row '$($e.Path)': Value and Default must be 'Key' or `$null" }
                    }
                    if ($null -eq $e.Value -and -not @($defs | Where-Object { $null -ne $_ }).Count) { throw "${rel}: key row '$($e.Path)': Value and Default are both `$null" }
                    if ($e.ContainsKey('Entry') -or $e.ContainsKey('Mask')) { throw "${rel}: key row '$($e.Path)' can't have Entry or Mask" }
                    continue
                }
                foreach ($k in 'Path', 'Name', 'Type', 'Value') { if (-not $e.ContainsKey($k)) { throw "${rel}: Registry entry is missing $k" } }
                # Default may be $null (= delete on Revert), but it must be written down
                if (-not $e.ContainsKey('Default')) { throw "${rel}: Registry entry '$($e.Name)' is missing Default (use `$null to delete on Revert)" }
                Test-AkariPartRowShape $e $rel
            }
        }
        'Choice' {
            if ($t.Value) {
                # a Choice over many settings: Value returns the current value, Apply sets $AkariValue, Revert = Default
                if ($t.Registry -or -not ($t.Apply -and $t.Revert)) { throw "${rel}: a Choice with Value needs Apply and Revert, and no Registry" }
                if ($t.Editable) { throw "${rel}: a Choice with Value can't be Editable" }
            } else {
                if (-not $t.Registry -or $t.Registry.Count -ne 1) { throw "${rel}: a Choice needs exactly one Registry entry (or Value, Apply and Revert)" }
                foreach ($k in 'Path', 'Name', 'Type') { if (-not $t.Registry[0].ContainsKey($k)) { throw "${rel}: Registry entry is missing $k" } }
                if ($t.Registry[0].ContainsKey('Entry') -or $t.Registry[0].ContainsKey('Mask')) { throw "${rel}: Entry and Mask are for a Toggle's rows, not a Choice's" }
            }
            if (-not $t.Choices) { throw "${rel}: a Choice needs Choices" }
            foreach ($k in 'Recommended', 'Default') { if (-not $h.ContainsKey($k)) { throw "${rel}: a Choice needs $k" } }
            if (-not $t.Editable -and $t.Recommended -notin @($t.Choices | ForEach-Object { $_.Value })) {
                throw "${rel}: Recommended must be one of the Choices"
            }
        }
        'Action' {
            if ($t.Winget) { Add-AkariWingetBlocks $t $rel }
            elseif ($t.After -or $t.Before) { throw "${rel}: Before and After are only for an Action with Winget" }
            if (-not $t.Apply) { throw "${rel}: an Action needs Apply" }
            # the file's text through .NET (Select-String took ~0.6 ms a file); a line, any case, as Select-String reads it
            $full = if ([IO.Path]::IsPathRooted($Path)) { $Path } else { Convert-Path -LiteralPath $Path }
            if (-not [regex]::IsMatch([IO.File]::ReadAllText($full), '(?im)^[ \t]*#[ \t]*Action:[ \t]*\S')) {
                throw "${rel}: an Action file needs a '# Action: <why it can't be a Toggle>' line"
            }
        }
    }
    foreach ($b in 'Apply', 'Revert', 'Detect', 'Check') {
        if ($t.$b -and "$($t.$b)" -match '(?i)\b(Pause|Read-Host|Clear-Host)\b') { throw "${rel}: $b uses $($Matches[1]); tweaks must not be interactive" }
    }
    $t
}

# an app from winget (an Action with Winget): the engine runs Before, installs it (Core\Winget.ps1), then runs After;
# Detect = installed. Sets $t.Apply and $t.Detect; throws "<rel>: <reason>" on a bad id or source. The loader and the
# individual scripts (build\Scripts.ps1) call it.
function Add-AkariWingetBlocks($t, [string]$rel) {
    if ($t.Apply) { throw "${rel}: an Action with Winget gets its Apply from the engine; put extra steps in Before / After" }
    $ids = @($t.Winget)
    foreach ($i in $ids) { if ($i -notmatch '^[\w.+-]+$') { throw "${rel}: Winget id '$i' is not a package id" } }
    # WingetSource 'msstore': a Microsoft Store app (its id is a Store product id)
    $src = if ($t.WingetSource) { [string]$t.WingetSource } else { 'winget' }
    if ($src -notin 'winget', 'msstore') { throw "${rel}: WingetSource must be winget or msstore" }
    $tail = if ($src -eq 'msstore') { " 'msstore'" } else { '' }
    $t.Apply = [scriptblock]::Create((@($t.Before | Where-Object { $_ } | ForEach-Object { "$_" }) + @($ids | ForEach-Object { "Install-AkariWingetPackage '$_'$tail" }) + @("$($t.After)")) -join "`n")
    $t.Detect = [scriptblock]::Create((@($ids | ForEach-Object { "(Test-AkariWingetInstalled '$_'$tail)" }) -join ' -and '))
}

# a value row owning part of its value (Core\Registry.ps1 Test-AkariPartRow): Entry on a String, its name and texts
# without ';' or '=' in the name and no ';' or edge spaces in a text; Mask on a Binary, Value as long as it, Default at least as long
# (Default never $null: the mask's bits need a Windows value). Throws.
function Test-AkariPartRowShape([hashtable]$e, [string]$rel) {
    $hasEntry = $e.ContainsKey('Entry'); $hasMask = $e.ContainsKey('Mask')
    if (-not $hasEntry -and -not $hasMask) { return }
    $what = "Registry entry '$($e.Name)'"
    if ($hasEntry -and $hasMask) { throw "${rel}: $what has both Entry and Mask" }
    # each value once, a [byte[]] whole (an if statement's output would spread it)
    $vals = [Collections.Generic.List[object]]::new()
    $vals.Add($e.Value)
    if ($e.Default -is [hashtable]) { foreach ($d in $e.Default.Values) { $vals.Add($d) } } else { $vals.Add($e.Default) }
    if ($hasEntry) {
        if ($e.Type -ne 'String') { throw "${rel}: $what has Entry, so its Type must be String" }
        if (-not "$($e.Entry)".Trim() -or "$($e.Entry)" -match '[;=]' -or "$($e.Entry)" -ne "$($e.Entry)".Trim()) { throw "${rel}: $what's Entry must be a name without ';', '=' or edge spaces" }
        if ($null -eq $e.Value) { throw "${rel}: $what's Value can't be `$null (the entry's text)" }
        foreach ($x in $vals) {
            if ($null -ne $x -and ("$x" -match ';' -or "$x" -ne "$x".Trim())) { throw "${rel}: $what's entry texts can't hold ';' or edge spaces" }
        }
        return
    }
    if ($e.Type -ne 'Binary') { throw "${rel}: $what has Mask, so its Type must be Binary" }
    # the bytes as numbers: hex text ('0e,0c') or a [byte[]] (the loader runs without Registry.ps1 in tests)
    $bytes = { param($x) if ($x -is [string]) { @(foreach ($h in $x.Split(',')) { if ($h.Trim()) { [Convert]::ToByte($h.Trim(), 16) } }) } else { @($x) } }
    $m = @(& $bytes $e.Mask)
    if (-not @($m | Where-Object { $_ }).Count) { throw "${rel}: $what's Mask has no bit set" }
    # Value as long as the Mask; a Default may be longer: the whole value a write starts from when there is none
    foreach ($x in $vals) {
        if ($null -eq $x) { throw "${rel}: $what has Mask, so its Value and Default can't be `$null" }
    }
    if (@(& $bytes $e.Value).Count -ne $m.Count) { throw "${rel}: $what's Value must be as long as its Mask" }
    foreach ($x in $vals | Select-Object -Skip 1) {
        if (@(& $bytes $x).Count -lt $m.Count) { throw "${rel}: $what's Default must be at least as long as its Mask" }
    }
}

# one owner per registry value (M3 plan): the id of a loaded Tweak that already has one of $Tweak's rows (the same
# value, or anything inside a key another Tweak deletes or creates, or a key around another Tweak's values), else
# $null. $Owners: the rows loaded so far, @{ Id; Path; Name } (Name $null = a key row). Paths compare without case.
# One owner per registry value. A row clashes with an earlier Tweak's row when both set the same value, when it is
# inside an earlier key row, or when it is a key row with an earlier row inside it. The rows loaded so far are kept
# indexed (comparing every pair took ~18 s for the real tree): New-AkariOwnerIndex, Add-AkariRegistryOwner; then
# Find-AkariRegistryOwner <tweak> <index> -> the first owner's id, or $null.
# string work, not -replace: it runs for every row of every Tweak
function ConvertTo-AkariOwnerPath([string]$Path) {
    if ($Path.StartsWith('HKEY_CURRENT_USER\', [StringComparison]::OrdinalIgnoreCase)) { $Path = 'HKCU:\' + $Path.Substring(18) }
    elseif ($Path.StartsWith('HKEY_LOCAL_MACHINE\', [StringComparison]::OrdinalIgnoreCase)) { $Path = 'HKLM:\' + $Path.Substring(19) }
    $Path.TrimEnd('\').ToLower()
}

# ValueRows = 'path|name' of value rows, KeyRows = paths of key rows, Under = every row's path and each key above it;
# each -> id. Parts = 'path|name' of rows owning part of a value (Entry, Mask) -> @(@{ Id; Entry; Mask }): two of them
# clash only on the same entry or a bit both masks set; a whole-value row clashes with any of them.
function New-AkariOwnerIndex { @{ ValueRows = @{}; KeyRows = @{}; Under = @{}; Parts = @{} } }

# a Mask as numbers (hex text or bytes), $null for no Mask
function Get-AkariOwnerMask($Mask) {
    if ($null -eq $Mask) { return $null }
    if ($Mask -is [string]) { return , @(foreach ($h in $Mask.Split(',')) { if ($h.Trim()) { [Convert]::ToByte($h.Trim(), 16) } }) }
    , @($Mask)
}

# whether a part row (its Entry, or its Mask as numbers) clashes with one already loaded
function Test-AkariPartClash($Part, $Entry, $Mask) {
    if ($null -ne $Entry -and $null -ne $Part.Entry) { return "$Entry" -eq "$($Part.Entry)" }
    if ($null -ne $Mask -and $null -ne $Part.Mask) {
        for ($i = 0; $i -lt [Math]::Min($Mask.Count, $Part.Mask.Count); $i++) { if ($Mask[$i] -band $Part.Mask[$i]) { return $true } }
        return $false
    }
    $true
}

# a path, then each key above it, up to the hive
function Get-AkariOwnerParents([string]$Path) {
    $q = $Path
    while ($true) { $q; $i = $q.LastIndexOf('\'); if ($i -lt 0) { break }; $q = $q.Substring(0, $i) }
}

function Add-AkariRegistryOwner($Index, $Tweak) {
    foreach ($e in $Tweak.Registry) {
        $p = ConvertTo-AkariOwnerPath $e.Path
        if ($e.ContainsKey('Entry') -or $e.ContainsKey('Mask')) {
            $k = "$p|$($e.Name)"
            if (-not $Index.Parts.ContainsKey($k)) { $Index.Parts[$k] = [Collections.Generic.List[object]]::new() }
            $Index.Parts[$k].Add(@{ Id = $Tweak.Id; Entry = $e.Entry; Mask = (Get-AkariOwnerMask $e.Mask) })
        } else {
            $map, $k = if ($e.ContainsKey('Name')) { $Index.ValueRows, "$p|$($e.Name)" } else { $Index.KeyRows, $p }
            if (-not $map.ContainsKey($k)) { $map[$k] = $Tweak.Id }
        }
        # the path, then each key above it (Get-AkariOwnerParents inline: a function's output for every row was slow)
        $q = $p
        while ($true) { if (-not $Index.Under.ContainsKey($q)) { $Index.Under[$q] = $Tweak.Id }; $i = $q.LastIndexOf('\'); if ($i -lt 0) { break }; $q = $q.Substring(0, $i) }
    }
}

function Find-AkariRegistryOwner($Tweak, $Index) {
    foreach ($e in $Tweak.Registry) {
        $p = ConvertTo-AkariOwnerPath $e.Path
        $o = if ($e.ContainsKey('Name')) { $Index.ValueRows["$p|$($e.Name)"] } else { $Index.Under[$p] }
        if ($o) { return $o }
        $parts = if ($e.ContainsKey('Name')) { $Index.Parts["$p|$($e.Name)"] }
        if ($parts) {
            if (-not ($e.ContainsKey('Entry') -or $e.ContainsKey('Mask'))) { return $parts[0].Id }
            $m = Get-AkariOwnerMask $e.Mask
            foreach ($q in $parts) { if (Test-AkariPartClash $q $e.Entry $m) { return $q.Id } }
        }
        if ($Index.KeyRows.Count) {
            $q = $p
            while ($true) { if ($Index.KeyRows[$q]) { return $Index.KeyRows[$q] }; $i = $q.LastIndexOf('\'); if ($i -lt 0) { break }; $q = $q.Substring(0, $i) }
        }
    }
    $null
}

# @{ Tweaks; Groups; Problems; Ported } of a Tweaks folder: from the cache while it still matches the content of the
# files, else from the older cache file by file and the changed files (Resolve-AkariTweaks, Core\TweaksLoad.ps1), and
# cached again
function Get-AkariTweaks([string]$TweaksRoot) {
    # the file system path (.NET lists it below; a PSDrive path such as TestDrive:\ means nothing to it)
    $TweaksRoot = (Resolve-Path $TweaksRoot).ProviderPath
    if (-not $AkariTweaksCache) { return Import-AkariTweakTree $TweaksRoot }
    $r = Resolve-AkariTweaks $TweaksRoot $AkariTweaksCache
    if ($r.Save) {
        try {
            Save-AkariTweaksCache $AkariTweaksCache $r.Key $r.Loaded
            Save-AkariTweaksFileHashes $AkariTweaksCache $r.Key $r.Hashes
        } catch { if (Get-Command Write-ErrLog -ErrorAction SilentlyContinue) { Write-ErrLog "The Tweaks cache was not written: $($_.Exception.Message)" } }
    }
    $r.Loaded
}

# the *.ps1 files Import-AkariTweakTree reads: exactly <Section>\<Category>\file.ps1 (the legacy top-level files are
# not tweak files), hidden items left out as Get-ChildItem does, sorted as text
function Get-AkariTweakFiles([string]$TweaksRoot) {
    # listed through .NET (Get-ChildItem took ~0.15 s)
    $hidden = [IO.FileAttributes]::Hidden
    @(foreach ($sec in [IO.Directory]::GetDirectories($TweaksRoot)) {
        if ([IO.File]::GetAttributes($sec) -band $hidden) { continue }
        foreach ($cat in [IO.Directory]::GetDirectories($sec)) {
            if ([IO.File]::GetAttributes($cat) -band $hidden) { continue }
            foreach ($file in [IO.Directory]::GetFiles($cat, '*.ps1')) { if (-not ([IO.File]::GetAttributes($file) -band $hidden)) { $file } }
        }
    }) | Sort-Object
}

# reads every one-file Tweak of a Tweaks folder (a file system path). $Reuse: full path -> an already-loaded Tweak
# or Group from the cache (matched by content hash); $Files: the list Get-AkariTweakFiles returned
function Import-AkariTweakTree([string]$TweaksRoot, [hashtable]$Reuse = $null, [string[]]$Files = $null) {
    $tweaks = [System.Collections.Generic.List[object]]::new()
    $groups = [System.Collections.Generic.List[object]]::new()
    $problems = [System.Collections.Generic.List[object]]::new()
    if (-not $PSBoundParameters.ContainsKey('Files')) { $Files = @(Get-AkariTweakFiles $TweaksRoot) }
    $seen = @{}
    $owners = New-AkariOwnerIndex
    foreach ($f in $Files) {
        if ($Reuse -and $Reuse.ContainsKey($f)) { $t = $Reuse[$f] }
        else {
            try { $t = Import-AkariTweakFile $f $TweaksRoot }
            catch { $problems.Add([pscustomobject]@{ File = $f; Level = 'Error'; Message = $_.Exception.Message }); continue }
        }
        if ($seen.ContainsKey($t.Id)) {
            $problems.Add([pscustomobject]@{ File = $f; Level = 'Error'; Message = "Id '$($t.Id)' is already used by $($seen[$t.Id])" })
            continue
        }
        $seen[$t.Id] = $f
        if ($t.Kind -eq 'Group') {
            # the Group itself is not a Tweak of its own here: its Entries are (for the Installed kinds, only once the
            # GUI has read what is on the PC, through Resolve-AkariEntry)
            $groups.Add($t)
            if (-not $AkariEntryKinds[[string]$t.EntryKind].Rows) { continue }
            foreach ($r in $t.Entries) {
                $e = New-AkariEntry $t $r
                if ($seen.ContainsKey($e.Id)) {
                    $problems.Add([pscustomobject]@{ File = $f; Level = 'Error'; Message = "Id '$($e.Id)' is already used by $($seen[$e.Id])" })
                    continue
                }
                $seen[$e.Id] = $f
                $tweaks.Add($e)
            }
            continue
        }
        if ($t.Kind -eq 'Toggle' -and -not $t.Detect -and -not $t.Registry) {
            $problems.Add([pscustomobject]@{ File = $f; Level = 'Warning'; Message = 'no Detect: State falls back to what Akari last applied' })
        }
        # One-click's own steps are never listed as settings: they may set values the Tweaks own (One-click Lite)
        if ($t.Registry -and $t.Section -ne 'OneClick') {
            $owner = Find-AkariRegistryOwner $t $owners
            if ($owner) {
                $problems.Add([pscustomobject]@{ File = $f; Level = 'Error'; Message = "a registry value of '$($t.Id)' is already owned by '$owner' (one owner per value)" })
                $seen.Remove($t.Id)
                continue
            }
            Add-AkariRegistryOwner $owners $t
        }
        $tweaks.Add($t)
    }
    @{ Tweaks = $tweaks; Groups = $groups; Problems = $problems; Ported = (Get-AkariPorted $TweaksRoot $problems) }
}

# Tweaks\Ported.psd1: legacy id -> the one-file ids that fully replace it (ADR 0004). Guided hides a legacy row listed
# here; Optimize > Legacy keeps it. A broken file is a Problem and counts as empty.
function Get-AkariPorted([string]$TweaksRoot, $Problems) {
    $file = Join-Path $TweaksRoot 'Ported.psd1'
    $map = @{}
    if (-not (Test-Path $file)) { return $map }
    try {
        $data = Import-PowerShellDataFile $file
        foreach ($k in $data.Keys) { $map[[string]$k] = [string[]]@($data[$k]) }
    } catch { $Problems.Add([pscustomobject]@{ File = $file; Level = 'Error'; Message = "Ported.psd1: $($_.Exception.Message)" }) }
    $map
}

# Problems for Ported.psd1 ids that don't exist: the key must be a legacy id, every value a one-file id. Pure.
function Test-AkariPorted([hashtable]$Ported, $Tweaks) {
    $legacy = @($Tweaks | Where-Object { $_.Legacy } | ForEach-Object { $_.Id })
    $new = @($Tweaks | Where-Object { -not $_.Legacy } | ForEach-Object { $_.Id })
    foreach ($k in $Ported.Keys) {
        if ($k -notin $legacy) { [pscustomobject]@{ File = 'Tweaks\Ported.psd1'; Level = 'Error'; Message = "'$k' is not a legacy id" } }
        foreach ($v in $Ported[$k]) {
            if ($v -notin $new) { [pscustomobject]@{ File = 'Tweaks\Ported.psd1'; Level = 'Error'; Message = "'$k' -> '$v' is not a one-file Tweak id" } }
        }
    }
}
