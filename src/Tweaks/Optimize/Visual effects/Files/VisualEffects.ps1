# performance-visual-effects' helpers (VisualEffects.ps1, dot-sourced by its blocks): Performance Options' four choices
# over the effects in Effects.psd1, each written and read through its Toggle's own row. A pick = each effect on or off:
# Default = every Toggle reverted (Windows' own values), Appearance = every effect on, Performance = every effect off,
# AkariOS = AkariOff's effects off, the rest on.
$VisualFxPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects'
$VisualFxSetting = @{ Default = $null; Appearance = 1; Performance = 2; AkariOS = 3 }

function Get-VisualEffects { (Import-PowerShellDataFile (Join-Path $PSScriptRoot 'Effects.psd1')).Effects }

# each effect on ($true) or off for a pick; Default = Windows' own: every effect on but the one whose Toggle turns it on
# (Save taskbar thumbnail previews). Pure.
function Get-VisualEffectsWanted([string]$Mode, $Effects) {
    foreach ($e in $Effects) {
        switch ($Mode) {
            'Default' { $e.Off -eq 'Apply' }
            'Appearance' { $true }
            'Performance' { $false }
            'AkariOS' { -not $e.AkariOff }
            default { throw "Unknown visual effects pick '$Mode'" }
        }
    }
}

# the Toggle's Mode for each effect of a pick: Default = every Toggle reverted, else the Mode leaving it on or off. Pure.
function Get-VisualEffectsPlan([string]$Mode, $Effects) {
    $want = @(Get-VisualEffectsWanted $Mode $Effects)
    for ($i = 0; $i -lt @($Effects).Count; $i++) {
        $offIsApply = @($Effects)[$i].Off -eq 'Apply'
        if ($Mode -eq 'Default' -or $want[$i] -eq $offIsApply) { 'Revert' } else { 'Apply' }
    }
}

# the pick for each effect on or off ($On, in Effects.psd1's order), else $null (Custom). Pure.
function Find-VisualEffectsMode([bool[]]$On, $Effects) {
    foreach ($mode in 'Default', 'AkariOS', 'Appearance', 'Performance') {
        $want = @(Get-VisualEffectsWanted $mode $Effects)
        if (-not (Compare-Object $want $On -SyncWindow 0)) { return $mode }
    }
    $null
}

# the pick this PC is on, from each effect's Toggle State: an effect is on unless its State is the one its off Mode
# leaves (a value Windows never wrote reads Custom: on)
function Get-VisualEffectsMode {
    $effects = @(Get-VisualEffects)
    $on = foreach ($e in $effects) {
        $s = Get-AkariRegistryState @($e.Row)
        if ($s -eq 'Unknown') { throw "Visual effect $($e.Id) could not be read" }
        if ($e.Off -eq 'Apply') { $s -ne 'Optimized' } else { $s -eq 'Optimized' }
    }
    Find-VisualEffectsMode ([bool[]]@($on)) $effects
}

function Set-VisualEffectsMode([string]$Mode) {
    $effects = @(Get-VisualEffects)
    $plan = @(Get-VisualEffectsPlan $Mode $effects)
    for ($i = 0; $i -lt $effects.Count; $i++) { Invoke-AkariRegistry @($effects[$i].Row) $plan[$i] }
    $fx = $VisualFxSetting[$Mode]
    if ($null -eq $fx) { Remove-Reg $VisualFxPath 'VisualFXSetting' } else { Set-Reg $VisualFxPath 'VisualFXSetting' $fx 'DWord' }
}
