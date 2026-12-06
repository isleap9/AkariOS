# ---- run as administrator: this script again, elevated, with the same arguments (AKARI_SCRIPT_NO_ELEVATE: tests)
if (-not $env:AKARI_SCRIPT_NO_ELEVATE -and -not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $AkariArgs = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    foreach ($k in $PSBoundParameters.Keys) {
        $v = $PSBoundParameters[$k]
        if ($v -is [switch]) { if ($v) { $AkariArgs += " -$k" } } else { $AkariArgs += " -$k `"$(@($v) -join ',')`"" }
    }
    Start-Process powershell.exe -ArgumentList $AkariArgs -Verb RunAs
    exit
}
$ProgressPreference = 'SilentlyContinue'

# the menu's answer: a number from 1 to $Count, or 0 when the user typed 0 or nothing (cancel)
function Read-AkariScriptPick([int]$Count) {
    while ($true) {
        $r = "$(Read-Host ' ')".Trim()
        if ($r -eq '' -or $r -eq '0') { return 0 }
        if ($r -match '^\d+$' -and [int]$r -ge 1 -and [int]$r -le $Count) { return [int]$r }
        Write-Host "Type a number from 1 to $Count, or 0 to cancel."
    }
}

# y / n; anything else = no
function Confirm-AkariScript([string]$Question) {
    "$(Read-Host "$Question (y/N)")".Trim() -match '^(y|yes)$'
}

# what the Outcome means for the user, then the window waits for Enter (not when run with arguments)
function Exit-AkariScript([bool]$Unattended, $Outcomes = @()) {
    $o = @($Outcomes | Where-Object { $_ })
    if (@($o | Where-Object { $_.Reboot -and $_.Outcome -in 'Applied', 'Reverted' }).Count) { Write-Host "`nRestart the PC for this to take effect." -ForegroundColor Yellow }
    foreach ($f in @($o | Where-Object { $_.Outcome -eq 'Failed' })) { Write-Host "Failed: $($f.Id): $($f.Message)" -ForegroundColor Red }
    if (-not $Unattended) { [void](Read-Host "`nPress Enter to close") }
    if (@($o | Where-Object { $_.Outcome -eq 'Failed' }).Count) { exit 1 }
    exit 0
}
