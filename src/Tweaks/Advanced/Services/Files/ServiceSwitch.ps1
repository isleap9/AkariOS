# Steps the services-*-off Toggles' blocks share, dot-sourced inside them: . "$AkariTweakDir\Files\ServiceSwitch.ps1"
# Not a tweak. Which services: switches.psd1; their Windows start types: services.psd1. advanced-services-off changes the
# same services, so a Toggle reads what the PC has, whoever set it.

# the Toggle's services this Windows has: @{ Name; Start = its Windows start type }
function Get-SwitchServices([string]$Id) {
    $s = (Import-PowerShellDataFile "$AkariTweakDir\Files\switches.psd1")[$Id]
    $defaults = @{}
    foreach ($d in (Import-PowerShellDataFile "$AkariTweakDir\Files\services.psd1").Services) { $defaults[$d.Name] = $d.Default }
    foreach ($n in $s.Services) {
        if (Get-AkariRegKey "HKLM:\SYSTEM\CurrentControlSet\Services\$n") {
            @{ Name = $n; Start = if ($defaults[$n] -eq 2) { 'Automatic' } else { 'Manual' }; Again = $n -in $s.Start }
        }
    }
}

# Optimized = every one disabled; Default = none is (Windows picks Manual or Automatic by the PC); Custom = some are
function Get-SwitchState([string]$Id) {
    $all = @(Get-SwitchServices $Id)
    $off = @($all | Where-Object { (Get-AkariRegValue "HKLM:\SYSTEM\CurrentControlSet\Services\$($_.Name)" 'Start') -eq 4 })
    if (-not $off.Count) { 'Default' } elseif ($off.Count -eq $all.Count) { 'Optimized' } else { 'Custom' }
}

# disabled, then stopped now; one that won't stop goes at the next restart
function Disable-Switch([string]$Id) {
    $all = @(Get-SwitchServices $Id)
    foreach ($s in $all) { Set-AkariServiceStart $s.Name 'Disabled' }
    foreach ($s in $all) { try { Invoke-AkariServiceControl $s.Name 'Stop' } catch { "$($s.Name) stops at the next restart ($($_.Exception.Message))" } }
}

# the Windows start types back, then the service that brings it back started now
function Restore-Switch([string]$Id) {
    $all = @(Get-SwitchServices $Id)
    foreach ($s in $all) { Set-AkariServiceStart $s.Name $s.Start }
    foreach ($s in $all) {
        if (-not $s.Again) { continue }
        try { Invoke-AkariServiceControl $s.Name 'Start' } catch { "$($s.Name) starts at the next restart ($($_.Exception.Message))" }
    }
}
