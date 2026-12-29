# AkariOS native bridge (phase 3): one JSON object per line on stdin/stdout.
# Protocol lines start with @@AKARI@@; other output is plain log text for the UI.
param(
    [string]$Root = '',
    [string]$TweaksRoot = '',
    [string]$StateDir = '',
    [switch]$NoCache,
    [switch]$NoInstanceCheck
)
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [System.Text.Encoding]::UTF8
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if (-not $Root) {
    if ($env:AKARI_ROOT) { $Root = $env:AKARI_ROOT }
    else { $Root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\src')) }
}
if (-not [IO.Path]::IsPathRooted($Root)) { $Root = [IO.Path]::GetFullPath((Join-Path (Get-Location) $Root)) }

$AkariRoot = $Root
if (-not $TweaksRoot) { $TweaksRoot = Join-Path $Root 'Tweaks' }
if ($StateDir) {
    $AkariExpectedPath = Join-Path $StateDir 'expected.json'
    $AkariHistoryDir = Join-Path $StateDir 'history'
    $AkariOriginalsPath = Join-Path $StateDir 'originals.json'
    $AkariStatePath = Join-Path $StateDir 'state.json'
    $AkariLogFile = Join-Path $StateDir 'akari.log'
} else {
    $AkariExpectedPath = Join-Path $env:LOCALAPPDATA 'Akari\expected.json'
    $AkariHistoryDir = Join-Path $env:LOCALAPPDATA 'Akari\history'
    $AkariOriginalsPath = Join-Path $env:LOCALAPPDATA 'Akari\originals.json'
}
$AkariTweaksCache = if ($NoCache) { $null } else { Join-Path $env:ProgramData 'Akari\tweaks-cache.ps1' }

$CoreDir = Join-Path $Root 'Core'
foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Appx', 'Winget', 'AppSetup', 'System', 'Presets', 'Phases', 'Restore', 'History', 'Version') {
    . (Join-Path $CoreDir "$f.ps1")
}
. (Join-Path $CoreDir 'Legacy.ps1')
. (Join-Path $Root 'UI\Catalogue.ps1')

# Log lines go to stdout as plain text (the Rust side streams them as UI events) and to akari.log.
function Write-Log([string]$m) {
    if (-not $m -or -not $m.Trim()) { return }
    $m = $m.TrimEnd()
    try { if (Get-Command Write-ErrLog -ErrorAction SilentlyContinue) { Write-ErrLog $m } } catch { }
    [Console]::Out.WriteLine($m)
    [Console]::Out.Flush()
}

function Send-Bridge($Message) {
    $json = $Message | ConvertTo-Json -Depth 10 -Compress
    [Console]::Out.WriteLine('@@AKARI@@' + $json)
    [Console]::Out.Flush()
}

if (-not $NoInstanceCheck) {
    if (-not (Test-AkariSingleInstance)) {
        Send-Bridge ([ordered]@{ id = $null; ok = $false; error = 'AkariOS is already running' })
        exit 3
    }
}

$script:BridgeLoaded = $null

function Get-BridgeLoaded {
    if ($script:BridgeLoaded) { return $script:BridgeLoaded }
    $loaded = Get-AkariTweaks $TweaksRoot
    $legacy = @(Import-AkariLegacyTweaks $TweaksRoot)
    $all = [System.Collections.Generic.List[object]]::new()
    foreach ($t in $legacy) { $all.Add($t) }
    foreach ($t in $loaded.Tweaks) { $all.Add($t) }
    $catalogue = New-AkariCatalogue $all
    $script:BridgeLoaded = @{
        Loaded = $loaded
        Legacy = $legacy
        All = $all
        Catalogue = $catalogue
    }
    $script:BridgeLoaded
}

function ConvertTo-BridgeChoice($Choice) {
    if ($Choice -is [System.Collections.IDictionary]) {
        $value = if ($Choice.Contains('Value')) { [string]$Choice['Value'] } else { [string]$Choice['Label'] }
        $label = if ($Choice.Contains('Label') -and $Choice['Label']) { [string]$Choice['Label'] } else { $value }
        $risk = if ($Choice.Contains('Risk')) { [string]$Choice['Risk'] } else { '' }
        return [ordered]@{ value = $value; label = $label; risk = $risk }
    }
    $text = [string]$Choice
    [ordered]@{ value = $text; label = $text; risk = '' }
}

function ConvertTo-BridgeTweak($T) {
    $choices = [System.Collections.Generic.List[object]]::new()
    if ($T.Kind -eq 'Choice' -and $T.Choices) {
        foreach ($c in @($T.Choices)) { $choices.Add((ConvertTo-BridgeChoice $c)) }
    }
    $source = [string]$T.Source
    if ($source -and $source.StartsWith($Root)) { $source = $source.Substring($Root.Length).TrimStart('\') }
    $requires = @(foreach ($r in @($T.Requires)) { if ($r) { [string]$r } })
    $winget = @(foreach ($w in @($T.Winget)) { if ($w) { [string]$w } })
    [ordered]@{
        id          = [string]$T.Id
        name        = [string]$T.Name
        description = if ($null -ne $T.Description) { [string]$T.Description } else { '' }
        section     = [string]$T.Section
        category    = [string]$T.Category
        kind        = [string]$T.Kind
        risk        = [string]$T.Risk
        akarios     = [bool]$T.AkariOS
        guided      = [bool]$T.Guided
        requires    = @($requires)
        choices     = @($choices)
        default     = if ($null -ne $T.Default) { [string]$T.Default } else { '' }
        recommended = if ($null -ne $T.Recommended) { [string]$T.Recommended } else { '' }
        editable    = [bool]$T.Editable
        button      = [string]$T.Button
        appType     = if ($null -ne $T.AppType) { [string]$T.AppType } else { '' }
        safeMode    = [bool]$T.SafeMode
        reboot      = [bool]$T.Reboot
        restarts    = [bool]$T.Restarts
        explorer    = [bool]$T.Explorer
        legacy      = [bool]$T.Legacy
        group       = if ($null -ne $T.Group) { [string]$T.Group } else { '' }
        entryKind   = if ($null -ne $T.EntryKind) { [string]$T.EntryKind } else { '' }
        keep        = [bool]$T.Keep
        winget      = @($winget)
        confirm     = if ($null -ne $T.Confirm) { [string]$T.Confirm } else { '' }
        source      = $source
    }
}

function Get-BridgeCatalog {
    $state = Get-BridgeLoaded
    $loaded = $state.Loaded
    $tweaks = [System.Collections.Generic.List[object]]::new()
    foreach ($t in $state.All) { $tweaks.Add((ConvertTo-BridgeTweak $t)) }
    $problems = [System.Collections.Generic.List[object]]::new()
    foreach ($p in @($loaded.Problems)) {
        $file = [string]$p.File
        if ($file -and $file.StartsWith($Root)) { $file = $file.Substring($Root.Length).TrimStart('\') }
        $problems.Add([ordered]@{ file = $file; level = [string]$p.Level; message = [string]$p.Message })
    }
    $pages = [System.Collections.Generic.List[object]]::new()
    foreach ($s in @($state.Catalogue.Pages)) {
        $cats = [System.Collections.Generic.List[object]]::new()
        foreach ($p in @($s.Pages)) { $cats.Add([ordered]@{ key = [string]$p.Key; category = [string]$p.Category }) }
        $pages.Add([ordered]@{ section = [string]$s.Section; header = [string]$s.Header; pages = @($cats) })
    }
    [ordered]@{
        version       = [string]$AkariVersion
        count         = @($state.All).Count
        oneFileCount  = @($loaded.Tweaks).Count
        legacyCount   = @($state.Legacy).Count
        catalogueCount = @($state.Catalogue.Tweaks).Count
        tweaks        = @($tweaks)
        pages         = @($pages)
        problems      = @($problems)
    }
}

function Get-BridgeState([string[]]$Ids) {
    $state = Get-BridgeLoaded
    $byId = @{}
    foreach ($t in $state.All) { $byId[[string]$t.Id] = $t }
    if (-not $Ids -or $Ids.Count -eq 0) {
        $targets = @($state.All)
    } else {
        $targets = [System.Collections.Generic.List[object]]::new()
        foreach ($id in $Ids) {
            if (-not $byId.ContainsKey($id)) { throw "unknown Tweak id '$id'" }
            $targets.Add($byId[$id])
        }
    }
    $out = [System.Collections.Generic.List[object]]::new()
    foreach ($t in $targets) {
        $stateName = try { [string](Get-AkariState $t) } catch { 'Unknown' }
        $value = $null
        if ($t.Kind -eq 'Choice') {
            try {
                $raw = Get-AkariChoiceValue $t
                if ($raw -is [byte[]]) { $value = (($raw | ForEach-Object { $_.ToString('x2') }) -join '') }
                else { $value = $raw }
            } catch { $value = $null }
        }
        $out.Add([ordered]@{ id = [string]$t.Id; state = $stateName; value = $value })
    }
    return $out.ToArray()
}

function Invoke-BridgeChange([string]$Mode, [object[]]$Ids, $Value = $null) {
    $state = Get-BridgeLoaded
    $byId = @{}
    foreach ($t in $state.All) { $byId[[string]$t.Id] = $t }
    $items = [System.Collections.Generic.List[object]]::new()
    foreach ($raw in $Ids) {
        $id = [string]$raw
        if (-not $byId.ContainsKey($id)) { throw "unknown Tweak id '$id'" }
        $item = @{ Id = $id; Mode = $Mode }
        if ($Mode -eq 'Apply' -and $null -ne $Value) { $item.Value = $Value }
        $items.Add($item)
    }
    $outcomes = @()
    if ($items.Count -eq 1) {
        $outcomes = @(Invoke-AkariTimedTweak $byId[$items[0].Id] $Mode $items[0].Value)
    } elseif ($items.Count -gt 1) {
        $outcomes = @(Invoke-AkariPlan $items.ToArray() $state.All)
    }
    $out = [System.Collections.Generic.List[object]]::new()
    foreach ($o in @($outcomes)) {
        if ($null -eq $o -or -not $o.PSObject.Properties['Outcome']) { continue }
        $out.Add([ordered]@{
            Id = [string]$o.Id; Mode = [string]$o.Mode; Outcome = [string]$o.Outcome
            Reboot = [bool]$o.Reboot; Message = [string]$o.Message; Seconds = [double]$o.Seconds
        })
    }
    return $out.ToArray()
}

. "$PSScriptRoot\SystemInfo.ps1"


while ($true) {
    $line = [Console]::In.ReadLine()
    if ($null -eq $line) { break }
    if (-not $line.Trim()) { continue }
    $id = $null
    try {
        $req = $line | ConvertFrom-Json
        $id = $req.id
        $cmd = [string]$req.cmd
        switch ($cmd) {
            'ping' {
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = 'pong' })
            }
            'system' {
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = (Get-BridgeSystemInfo) })
            }
            'catalog' {
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = (Get-BridgeCatalog) })
            }
            'state' {
                $ids = @()
                if ($req.PSObject.Properties.Name -contains 'ids' -and $req.ids) { $ids = @($req.ids | ForEach-Object { [string]$_ }) }
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = @(Get-BridgeState $ids) })
            }
            'apply' {
                $ids = @($req.ids | ForEach-Object { [string]$_ })
                $value = if ($req.PSObject.Properties.Name -contains 'value') { $req.value } else { $null }
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = @(Invoke-BridgeChange 'Apply' $ids $value) })
            }
            'revert' {
                $ids = @($req.ids | ForEach-Object { [string]$_ })
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = @(Invoke-BridgeChange 'Revert' $ids $null) })
            }
            'restorepoint' {
                $rp = New-AkariRestorePoint 'AkariOS'
                Send-Bridge ([ordered]@{ id = $id; ok = $true; data = [ordered]@{ ok = [bool]$rp.Ok; message = [string]$rp.Message } })
            }
            default {
                Send-Bridge ([ordered]@{ id = $id; ok = $false; error = "unknown command '$cmd'" })
            }
        }
    } catch {
        Send-Bridge ([ordered]@{ id = $id; ok = $false; error = $_.Exception.Message })
    }
}
