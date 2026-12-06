# A Tweak's own values, as they were before AkariOS first changed them (plan docs/plans/2026-12-06-port-native-features.md
# part 1; the native AkariOS.Core/Tweaks/Originals.cs, after Akari Dash's Original Values). originals.json at
# $AkariOriginalsPath (Akari.ps1: next to akari.log; unset = nothing kept, tests set their own) =
# { "id": { "When"; "Rows": [ { Path; Name; Exists; Kind; Data; Entry?; Mask? } ] } }, the rows as History.ps1 reads them.
# Kept by Invoke-AkariPlan on a Tweak's first Applied / Reverted (only one Undo can put back exactly:
# Test-AkariUndoable), never overwritten (a row the Tweak has gained since is added), gone once undone. Undo writes these
# values back, where a Revert writes Windows' default. Dot-sourced by History.ps1, so loaded wherever a Run runs.

# the Tweak's rows as they are now, before a change; $null for one Undo can't put back
function Get-AkariOriginalRows($Tweak) {
    if (-not (Test-AkariUndoable $Tweak)) { return $null }
    $rows = @(foreach ($r in @($Tweak.Registry | Where-Object { $_ })) {
        Read-AkariUndoRow $r.Path $r.Name $r.Entry $(if ($null -ne $r.Mask) { (@(ConvertTo-AkariBytes $r.Mask) | ForEach-Object { '{0:x2}' -f $_ }) -join ',' })
    })
    # a kind Undo can't write back exactly (REG_NONE and other raw bytes)
    foreach ($r in $rows) { if ($r.Data -is [byte[]] -or ($r.Exists -and $r.Kind -notin 'String', 'ExpandString', 'DWord', 'QWord', 'Binary', 'MultiString')) { return $null } }
    , $rows
}

# every saved Tweak: id -> @{ When; Rows }; a file that can't be read is set aside (.bad), never overwritten: it may
# hold the only copy of the user's values
function Read-AkariOriginals {
    $all = @{}
    if (-not $AkariOriginalsPath -or -not [IO.File]::Exists($AkariOriginalsPath)) { return $all }
    try {
        $j = [IO.File]::ReadAllText($AkariOriginalsPath) | ConvertFrom-Json -ErrorAction Stop
        if ($j -isnot [Management.Automation.PSCustomObject]) { throw 'not an object' }
    } catch {
        try { Move-Item -LiteralPath $AkariOriginalsPath -Destination "$AkariOriginalsPath.bad" -Force } catch { Write-ErrLog "originals: $($_.Exception.Message)" }
        return $all
    }
    foreach ($p in $j.PSObject.Properties) {
        if (-not $p.Value -or $null -eq $p.Value.Rows) { continue }
        $all[$p.Name] = @{ When = [string]$p.Value.When; Rows = @(foreach ($r in @($p.Value.Rows)) {
            if (-not $r) { continue }
            $row = @{ Path = [string]$r.Path; Name = [string]$r.Name; Exists = [bool]$r.Exists; Kind = [string]$r.Kind; Data = $r.Data }
            if ($r.Data -is [object[]]) { $row.Data = [string[]]@($r.Data) }
            if ($null -ne $r.Entry) { $row.Entry = [string]$r.Entry }
            if ($null -ne $r.Mask) { $row.Mask = [string]$r.Mask }
            $row
        }) }
    }
    $all
}

# written beside and moved over, so a crash halfway never loses the file; ids in order, as the native app writes it
function Save-AkariOriginals($All) {
    $o = [ordered]@{}
    foreach ($id in @($All.Keys | Sort-Object)) {
        $o[$id] = [ordered]@{ When = $All[$id].When; Rows = @(foreach ($r in @($All[$id].Rows)) {
            $x = [ordered]@{ Path = $r.Path; Name = $r.Name; Exists = [bool]$r.Exists; Kind = $r.Kind; Data = $r.Data }
            if ($r.Entry) { $x.Entry = $r.Entry }
            if ($r.Mask) { $x.Mask = $r.Mask }
            $x
        }) }
    }
    New-Item ([IO.Path]::GetDirectoryName($AkariOriginalsPath)) -ItemType Directory -Force | Out-Null
    $tmp = "$AkariOriginalsPath.tmp"
    [IO.File]::WriteAllText($tmp, (ConvertTo-Json $o -Depth 8), [Text.UTF8Encoding]::new($false))
    Move-Item -LiteralPath $tmp -Destination $AkariOriginalsPath -Force
}

function Get-AkariOriginal([string]$Id) { (Read-AkariOriginals)[$Id] }

function Test-AkariSameRowPlace($A, $B) {
    "$($A.Path)" -eq "$($B.Path)" -and "$($A.Name)" -eq "$($B.Name)" -and "$($A.Entry)" -eq "$($B.Entry)" -and "$($A.Mask)" -eq "$($B.Mask)"
}

# the change went through: the rows it had before are kept, unless an earlier change saved them
function Add-AkariOriginal([string]$Id, $Before, [datetime]$Now = (Get-Date)) {
    if (-not $AkariOriginalsPath -or $null -eq $Before) { return }
    try {
        $all = Read-AkariOriginals
        $old = $all[$Id]
        $add = @(foreach ($b in @($Before)) { if (-not $old -or -not @($old.Rows | Where-Object { Test-AkariSameRowPlace $_ $b }).Count) { $b } })
        if (-not $add.Count) { return }
        $all[$Id] = if ($old) { @{ When = $old.When; Rows = @($old.Rows) + $add } } else { @{ When = $Now.ToString('o'); Rows = $add } }
        Save-AkariOriginals $all
    } catch { Write-ErrLog "originals: $($_.Exception.Message)" }
}

function Remove-AkariOriginal([string]$Id) {
    if (-not $AkariOriginalsPath) { return }
    $all = Read-AkariOriginals
    if ($all.ContainsKey($Id)) { $all.Remove($Id); Save-AkariOriginals $all }
}

# (pure) the text a row compares by: a Mask row only its bits
function Get-AkariRowCompareText($Row, [string]$Mask) {
    if (-not $Row.Exists) { return '<missing>' }
    if ($Mask) {
        $bytes = @(ConvertFrom-AkariHex ([string]$Row.Data)); $m = @(ConvertFrom-AkariHex $Mask)
        return "$($Row.Kind)|" + ((0..($m.Count - 1) | ForEach-Object { if ($_ -lt $bytes.Count) { $bytes[$_] -band $m[$_] } else { 0 } }) -join ',')
    }
    "$($Row.Kind)|" + $(if ($Row.Data -is [array]) { @($Row.Data) -join "`0" } else { "$($Row.Data)" })
}

# whether any saved value differs from what the PC has now (nothing to undo otherwise)
function Test-AkariOriginalDiffers($Original) {
    foreach ($r in @($Original.Rows)) {
        $now = Read-AkariUndoRow $r.Path $r.Name $r.Entry $r.Mask
        if ((Get-AkariRowCompareText $r $r.Mask) -ne (Get-AkariRowCompareText $now $r.Mask)) { return $true }
    }
    $false
}

# Undo for one Tweak: its saved values written back as one unit (a failing row puts the ones written back), then
# forgotten and its expected.json entry removed; throws when it can't
function Invoke-AkariOriginalUndo([string]$Id) {
    $o = Get-AkariOriginal $Id
    if (-not $o) { throw "its earlier values aren't saved any more" }
    $now = @(foreach ($r in @($o.Rows)) { Read-AkariUndoRow $r.Path $r.Name $r.Entry $r.Mask })
    $n = 0
    try { foreach ($r in @($o.Rows)) { Restore-AkariUndoRow $r; $n++ } }
    catch {
        $err = $_
        for ($k = $n; $k -ge 0; $k--) { try { Restore-AkariUndoRow $now[$k] } catch { Write-ErrLog "originals: $($_.Exception.Message)" } }
        throw $err
    }
    Remove-AkariOriginal $Id
    if (Get-Command Remove-AkariExpected -ErrorAction SilentlyContinue) { Remove-AkariExpected $Id }
}

# ---- "What it changes" (the native TweakDetails): every value of a Tweak's rows, read only

$AkariDetailsAllCode = "This tweak runs its own steps, so its changes can't be listed one by one."
$AkariDetailsSomeCode = "It also runs a step of its own that isn't listed here."
$AkariDetailsCantRead = "Its values can't be read on this PC."

# (pure) a value as people read it: numbers with their hex when large, bytes as hex (the first 16), a list joined
function Format-AkariRegText($V, [string]$Type) {
    if ($null -eq $V) { return 'Not set' }
    # the registry reads a Binary back as a list of numbers
    if ($Type -eq 'Binary' -and $V -is [array]) { $V = [byte[]]@($V) }
    if ($V -is [byte[]]) {
        if (-not $V.Length) { return '(empty)' }
        $t = (@($V | Select-Object -First 16 | ForEach-Object { '{0:x2}' -f $_ })) -join ' '
        if ($V.Length -gt 16) { $t += " $([char]0x2026) ($($V.Length) bytes)" }
        return $t
    }
    if ($V -is [string]) {
        if ($Type -eq 'Binary' -and $V.Contains(',')) { return Format-AkariRegText (ConvertFrom-AkariHex $V) $Type }
        if (-not $V.Length) { return '(empty)' }
        return $V
    }
    if ($V -is [array]) { return (@($V) | ForEach-Object { "$_" }) -join ', ' }
    if ($V -is [int] -and $V -lt 0) { $V = [uint32]([int64]$V + 4294967296) }
    if ($V -is [int] -or $V -is [uint32] -or $V -is [int64] -or $V -is [uint64] -or $V -is [long]) {
        $n = [uint64]$V
        if ($n -lt 1000) { return "$n" }
        return "$n (0x$($n.ToString('X')))"
    }
    "$V"
}

# a row's value as text: a key row says Key / No key
function Format-AkariDetailValue([hashtable]$Row, $V) {
    if (Test-AkariKeyRow $Row) { if ($null -eq $V) { return 'No key' } else { return 'Key' } }
    Format-AkariRegText $V $Row.Type
}

# @{ Id; Name; IsChoice; Rows = @{ Name; Path; Now; Applied; Default; Before ($null: not saved) }; Note; UndoWhen
# ($null: nothing to undo) }; nothing is written
function Get-AkariTweakDetails($Tweak) {
    $isChoice = $Tweak.Kind -eq 'Choice'
    $rows = @($Tweak.Registry | Where-Object { $_ })
    $out = @{ Id = $Tweak.Id; Name = $Tweak.Name; IsChoice = $isChoice; Rows = @(); Note = ''; UndoWhen = $null }
    if ($Tweak.After) { $out.Note = $AkariDetailsSomeCode }
    # a Choice over many settings, a script-block Toggle
    if ($Tweak.Value -or -not $rows.Count) { $out.Note = $AkariDetailsAllCode; return $out }
    $saved = Get-AkariOriginal $Tweak.Id
    try {
        $out.Rows = @(foreach ($r in $rows) {
            $key = Test-AkariKeyRow $r
            $part = -not $key -and (Test-AkariPartRow $r)
            $applied = if ($isChoice) { $Tweak.Recommended } else { $r.Value }
            $fallback = if ($isChoice) { Resolve-AkariDefault $Tweak.Default } else { Resolve-AkariDefault $r.Default }
            if ($part) { $applied = Get-AkariRowExpected $r $applied; $fallback = Get-AkariRowExpected $r $fallback }
            $now = if ($key) { Get-AkariRegKey $r.Path } elseif ($part) { Get-AkariRowValue $r } else { Get-AkariRegValue $r.Path $r.Name }
            $before = $null
            if (-not $key -and $saved) {
                $mask = if ($null -ne $r.Mask) { (@(ConvertTo-AkariBytes $r.Mask) | ForEach-Object { '{0:x2}' -f $_ }) -join ',' }
                $place = @{ Path = $r.Path; Name = $r.Name; Entry = $r.Entry; Mask = $mask }
                $b = @($saved.Rows | Where-Object { Test-AkariSameRowPlace $_ $place }) | Select-Object -First 1
                if ($b) {
                    $data = $b.Data
                    if ($b.Exists -and $mask) { $data = Get-AkariMaskedBytes (ConvertFrom-AkariHex ([string]$data)) $mask }
                    $before = if ($b.Exists) { Format-AkariDetailValue $r $data } else { 'Not set' }
                }
            }
            $name = if ($key) { "$($r.Path.Substring($r.Path.LastIndexOf('\') + 1)) (key)" } elseif ($null -ne $r.Entry) { "$($r.Name) $([char]0x203A) $($r.Entry)" } else { "$($r.Name)" }
            @{ Name = $name; Path = $r.Path; Now = Format-AkariDetailValue $r $now; Applied = Format-AkariDetailValue $r $applied
               Default = Format-AkariDetailValue $r $fallback; Before = $before }
        })
        if ($saved -and (Test-AkariOriginalDiffers $saved)) {
            $w = [datetime]::MinValue
            if ([datetime]::TryParse($saved.When, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind, [ref]$w)) { $out.UndoWhen = $w.ToLocalTime() } else { $out.UndoWhen = $w }
        }
    } catch {
        $out.Rows = @(); $out.Note = $AkariDetailsCantRead; $out.UndoWhen = $null
    }
    $out
}
