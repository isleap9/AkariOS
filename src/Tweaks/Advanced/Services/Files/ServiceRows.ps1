# Steps advanced-services-off's blocks share, dot-sourced inside them: . "$AkariTweakDir\Files\ServiceRows.ps1"
# Not a tweak (the Loader reads only <Section>\<Category>\*.ps1). The start types are in services.psd1.

# read once per block run (each block dot-sources this file again, so nothing outlives it): services.psd1 and which
# service keys this Windows has; a pick is read many times over (Get-ServicePick, Get-ServiceUndoRows)
$ServiceRowsCache = @{ Data = $null; Keys = @{} }
function Get-ServiceData {
    if (-not $ServiceRowsCache.Data) { $ServiceRowsCache.Data = Import-PowerShellDataFile "$AkariTweakDir\Files\services.psd1" }
    $ServiceRowsCache.Data
}
function Test-ServiceKey([string]$Path) {
    if (-not $ServiceRowsCache.Keys.ContainsKey($Path)) { $ServiceRowsCache.Keys[$Path] = [bool](Get-AkariRegKey $Path) }
    $ServiceRowsCache.Keys[$Path]
}

# the Start rows of a pick (Off, Light, Manual or Default) for the services this Windows has: Value = the pick's
# start type, Default = Windows'
function Get-ServiceRows([string]$Pick) {
    $d = Get-ServiceData
    foreach ($s in $d.Services) {
        $v = switch ($Pick) {
            'Off' { if ($null -ne $s.Off) { $s.Off } else { $s.Default } }
            'Light' { if ($s.Name -in $d.Light) { 4 } else { $s.Default } }
            'Manual' { if ($s.Name -in $d.Manual) { 3 } else { $s.Default } }
            default { $s.Default }
        }
        $row = @{ Path = "HKLM:\SYSTEM\CurrentControlSet\Services\$($s.Name)"; Name = 'Start'; Type = 'DWord'; Value = $v; Default = $s.Default }
        if (Test-ServiceKey $row.Path) { $row }
    }
}

# the AkariOS pick's own rows: the few services it sets
function Get-AkariOSServiceRows {
    foreach ($a in (Get-ServiceData).AkariOS) {
        $row = @{ Path = "HKLM:\SYSTEM\CurrentControlSet\Services\$($a.Name)"; Name = 'Start'; Type = 'DWord'; Value = $a.Start; Default = $a.Default }
        if (Test-ServiceKey $row.Path) { $row }
    }
}

# what AkariOS puts back first: the rows Off, Light or Manual set, where more than half of that pick's changes are there
# (Windows keeps a few), at their Default; any other start type is the PC's own and stays
function Get-ServiceUndoRows {
    $own = @(Get-AkariOSServiceRows | ForEach-Object { $_.Path })
    $seen = @{}
    foreach ($pick in 'Off', 'Light', 'Manual') {
        $set = @(Get-ServiceRows $pick | Where-Object { $_.Value -ne $_.Default })
        $there = @($set | Where-Object { Test-AkariRegMatch (Get-AkariRegValue $_.Path 'Start') $_.Value })
        if ($there.Count * 2 -le $set.Count) { continue }
        foreach ($r in $there) {
            if ($r.Path -in $own -or $seen[$r.Path]) { continue }
            $seen[$r.Path] = $true
            $r.Value = $r.Default
            $r
        }
    }
}

# the pick every row is at now (AkariOS: its own rows are), or $null (a start type changed by hand or by another tool)
function Get-ServicePick {
    $now = @{}
    foreach ($r in @(Get-ServiceRows 'Default')) { $now[$r.Path] = Get-AkariRegValue $r.Path 'Start' }
    foreach ($pick in 'Default', 'Off', 'Light', 'Manual') {
        if (-not @(Get-ServiceRows $pick | Where-Object { -not (Test-AkariRegMatch $now[$_.Path] $_.Value) }).Count) { return $pick }
    }
    $own = @(Get-AkariOSServiceRows)
    if ($own.Count -and -not @($own | Where-Object { -not (Test-AkariRegMatch (Get-AkariRegValue $_.Path 'Start') $_.Value) }).Count) { return 'AkariOS' }
    $null
}

# sets the pick's rows (Default after AkariOS: its CDPUserSvc too; any other time that one is One-click's):
# as TrustedInstaller (many service keys are protected), then as admin for what that missed
function Set-ServicePick([string]$Pick) {
    $rows = if ($Pick -eq 'AkariOS') { @(Get-AkariOSServiceRows) + @(Get-ServiceUndoRows) } else { @(Get-ServiceRows $Pick) }
    if ($Pick -eq 'Default' -and (Get-ServicePick) -eq 'AkariOS') {
        $listed = @($rows | ForEach-Object { $_.Path })
        foreach ($r in @(Get-AkariOSServiceRows)) { if ($r.Path -notin $listed) { $r.Value = $r.Default; $rows += $r } }
    }
    Invoke-AkariRegistryTrusted $rows Apply
    foreach ($r in $rows) { try { Invoke-AkariRegistry @($r) Apply } catch { "Kept by Windows: $($r.Path) ($($_.Exception.Message))" } }
}
