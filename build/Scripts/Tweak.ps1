param(
    # no menu: Apply (the recommended setting, or -Value for a Choice) or Revert (the Windows default)
    [ValidateSet('Apply', 'Revert')][string]$Mode,
    # a Choice's value, as the menu lists it
    $Value,
    # the script's own run in Safe Mode, after the restart it set up
    [switch]$SafeModeRun
)
#<AkariOS:Common>
#<AkariOS:Embed>

# ---- what this script does
$Unattended = [bool]$Mode
$Tweak = ConvertTo-AkariTweak (& $AkariTweakFile) $PSCommandPath $false
$Host.UI.RawUI.WindowTitle = "$($Tweak.Name) (Administrator)"
$def = if ($Tweak.Kind -eq 'Choice') { Resolve-AkariDefault $Tweak.Default }

# the menu: @{ Label; Mode; Value; Typed }
$options = [Collections.Generic.List[object]]::new()
switch ($Tweak.Kind) {
    'Toggle' {
        $options.Add(@{ Label = "Apply$(if ($Tweak.AkariOS) { ' (AkariOS)' })"; Mode = 'Apply' })
        $options.Add(@{ Label = 'Windows default'; Mode = 'Revert' })
    }
    'Choice' {
        $hasDefault = $false
        foreach ($c in $Tweak.Choices) {
            $marks = @()
            if (Test-AkariRegMatch $c.Value $Tweak.Recommended) { $marks += 'Recommended' }
            $isDefault = $null -ne $def -and (Test-AkariRegMatch $c.Value $def)
            if ($isDefault) { $marks += 'Windows default'; $hasDefault = $true }
            $label = "$($c.Label)$(if ($marks) { " ($($marks -join ', '))" })"
            if ($isDefault) { $options.Add(@{ Label = $label; Mode = 'Revert' }) } else { $options.Add(@{ Label = $label; Mode = 'Apply'; Value = $c.Value }) }
        }
        if (-not $hasDefault) { $options.Add(@{ Label = 'Windows default'; Mode = 'Revert' }) }
        if ($Tweak.Editable) { $options.Add(@{ Label = 'Type a value'; Mode = 'Apply'; Typed = $true }) }
    }
    'Action' { $options.Add(@{ Label = "$($Tweak.Button)"; Mode = 'Apply' }) }
}

# a value typed on the command line or in the menu: one of the Choices' own values, else a number
function ConvertTo-AkariScriptValue($v) {
    $m = @($Tweak.Choices | Where-Object { "$($_.Value)" -eq "$v" }) | Select-Object -First 1
    if ($m) { return $m.Value }
    if ("$v" -match '^\d+$') { return [long]"$v" }
    $v
}

if ($Unattended) {
    $pick = @{ Mode = $Mode; Value = $(if ($null -ne $Value -and $Mode -eq 'Apply') { ConvertTo-AkariScriptValue $Value }) }
} else {
    Clear-Host
    Write-Host $Tweak.Name -ForegroundColor White
    Write-Host $Tweak.Description -ForegroundColor Gray
    if ($Tweak.Risk -ne 'Safe') { Write-Host "Risk: $($Tweak.Risk)" -ForegroundColor Yellow }
    $why = if ($Tweak.Requires) { Test-AkariRequirement $Tweak }
    if ($why) {
        Write-Host "`nNot for this PC: it $why." -ForegroundColor Yellow
        Exit-AkariScript $false
    }
    if ($Tweak.Kind -ne 'Action') {
        $now = Get-AkariState $Tweak
        $nowText = @{ Optimized = 'applied'; Default = 'Windows default'; Custom = 'something else'; Unknown = "can't be read" }[$now]
        Write-Host "Now: $nowText" -ForegroundColor DarkGray
    }
    Write-Host ''
    for ($i = 0; $i -lt $options.Count; $i++) { Write-Host "$($i + 1). $($options[$i].Label)" }
    Write-Host "0. Cancel`n"
    $n = Read-AkariScriptPick $options.Count
    if (-not $n) { exit 0 }
    $pick = $options[$n - 1]
    if ($pick.Typed) { $pick = @{ Mode = 'Apply'; Value = (ConvertTo-AkariScriptValue "$(Read-Host 'Value')".Trim()) } }
    if ($Tweak.Confirm -and $pick.Mode -eq 'Apply' -and -not (Confirm-AkariScript $Tweak.Confirm)) { exit 0 }
}

# a Safe Mode Tweak outside Safe Mode: what it needs first (a download: Safe Mode has no network), then a restart into
# Safe Mode, where Windows runs this script again (RunOnce '*'), which restarts back to normal when it is done
if ($Tweak.SafeMode -and -not (Test-AkariSafeMode) -and -not ($Tweak.Kind -eq 'Action' -and $pick.Mode -eq 'Revert')) {
    if (-not $Unattended -and -not (Confirm-AkariScript 'This runs in Safe Mode. Restart into Safe Mode now? It runs there, then the PC restarts back to normal')) { exit 0 }
    if ($Tweak.Prepare) {
        $AkariTweakDir = $PSScriptRoot
        try { Invoke-AkariTweakBlock $Tweak.Prepare $pick.Mode }
        catch { Write-Log "Failed: $($Tweak.Name): $($_.Exception.Message)"; Exit-AkariScript $Unattended @(New-AkariOutcome $Tweak.Id $pick.Mode 'Failed' $false $_.Exception.Message) }
    }
    $cmd = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode $($pick.Mode) -SafeModeRun"
    if ($null -ne $pick.Value) { $cmd += " -Value `"$($pick.Value)`"" }
    Register-AkariResume '*!akari-script' $cmd
    Set-AkariSafeBoot $true
    Write-Log 'Restarting into Safe Mode'
    Restart-AkariPC
    exit 0
}

$out = @(Invoke-AkariTweak $Tweak $pick.Mode $pick.Value)
if ($Tweak.Explorer -and @($out | Where-Object { $_.Outcome -in 'Applied', 'Reverted' }).Count) { Restart-AkariExplorer }
if ($SafeModeRun) {
    Set-AkariSafeBoot $false
    Write-Log 'Restarting back to normal'
    Restart-AkariPC
    exit 0
}
Exit-AkariScript $Unattended $out
