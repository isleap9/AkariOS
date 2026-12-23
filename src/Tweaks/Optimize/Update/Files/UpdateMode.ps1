# update-mode's helpers (UpdateMode.ps1, dot-sourced by its blocks): Windows Update in one pick.
# Paused writes the pause dates, FlightSettingsMaxPauseDays and the paused statuses (Home and Pro UX values).
# Security updates only and Notify only write the WinMint-style policies and deferral values; Off disables the three
# update services and the update tasks, then writes the block policies; Default clears every value and restores the
# services and tasks. Every pick first clears the others' values. Services and tasks go through Core\System.ps1.
$UpdateModePolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
$UpdateModePolicyRoots = @($UpdateModePolicy, 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate')
$UpdateModeUx = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'
$UpdateModeServices = @(
    @{ Name = 'wuauserv'; Start = 'Manual' }
    @{ Name = 'UsoSvc'; Start = 'Automatic' }
    @{ Name = 'WaaSMedicSvc'; Start = 'Manual' }
)
$UpdateModeTaskFolders = @(
    '\Microsoft\Windows\InstallService\'
    '\Microsoft\Windows\UpdateOrchestrator\'
    '\Microsoft\Windows\UpdateAssistant\'
    '\Microsoft\Windows\WaaSMedic\'
    '\Microsoft\Windows\WindowsUpdate\'
)
$UpdateModeUxNames = @(
    'PauseFeatureUpdatesStartTime', 'PauseFeatureUpdatesEndTime', 'PauseQualityUpdatesStartTime', 'PauseQualityUpdatesEndTime'
    'PauseUpdatesStartTime', 'PauseUpdatesExpiryTime', 'PausedQualityDate', 'PausedFeatureDate', 'PausedFeatureStatus', 'PausedQualityStatus'
    'FlightSettingsMaxPauseDays', 'BranchReadinessLevel', 'DeferFeatureUpdates', 'DeferFeatureUpdatesPeriodInDays'
    'DeferQualityUpdates', 'DeferQualityUpdatesPeriodInDays'
)
$UpdateModePolicyNames = @(
    'WUServer', 'WUStatusServer', 'UpdateServiceUrlAlternate', 'DoNotConnectToWindowsUpdateInternetLocations', 'SetDisableUXWUAccess'
    'DeferFeatureUpdates', 'DeferFeatureUpdatesPeriodInDays', 'DeferQualityUpdates', 'DeferQualityUpdatesPeriodInDays', 'ExcludeUpdateClassifications'
)
$UpdateModeAuNames = @('NoAutoUpdate', 'AUOptions', 'UseWUServer')

function Get-UpdateModePolicyValue([string]$SubKey, [string]$Name) {
    foreach ($r in $UpdateModePolicyRoots) {
        $p = if ($SubKey) { "$r\$SubKey" } else { $r }
        $v = Get-AkariRegValue $p $Name
        if ($null -ne $v) { return $v }
    }
    return $null
}

function Set-UpdateModePolicyValue([string]$SubKey, [string]$Name, $Value, [string]$Type = 'DWord') {
    foreach ($r in $UpdateModePolicyRoots) {
        $p = if ($SubKey) { "$r\$SubKey" } else { $r }
        Set-Reg $p $Name $Value $Type
    }
}

function Clear-UpdateModeValues {
    foreach ($n in $UpdateModeUxNames) { Remove-Reg $UpdateModeUx $n }
    foreach ($r in $UpdateModePolicyRoots) {
        foreach ($n in $UpdateModePolicyNames) { Remove-Reg $r $n }
        foreach ($n in $UpdateModeAuNames) { Remove-Reg "$r\AU" $n }
    }
}

# whether none of the values update-mode writes is there
function Test-UpdateModeClean {
    foreach ($n in $UpdateModeUxNames) { if ($null -ne (Get-AkariRegValue $UpdateModeUx $n)) { return $false } }
    foreach ($r in $UpdateModePolicyRoots) {
        foreach ($n in $UpdateModePolicyNames) { if ($null -ne (Get-AkariRegValue $r $n)) { return $false } }
        foreach ($n in $UpdateModeAuNames) { if ($null -ne (Get-AkariRegValue "$r\AU" $n)) { return $false } }
    }
    foreach ($s in $UpdateModeServices) { if ((Get-AkariRegValue "$AkariServicesRoot\$($s.Name)" 'Start') -eq 4) { return $false } }
    $true
}

function Restore-UpdateModeServices {
    $off = $false
    foreach ($s in $UpdateModeServices) { if ((Get-AkariRegValue "$AkariServicesRoot\$($s.Name)" 'Start') -eq 4) { $off = $true } }
    if (-not $off) { return }
    foreach ($s in $UpdateModeServices) { Set-AkariServiceStart $s.Name $s.Start }
    foreach ($folder in $UpdateModeTaskFolders) {
        $tasks = try { @(Get-AkariTasks $folder) } catch { @() }
        foreach ($t in $tasks) {
            if (-not $t.Enabled) { Set-AkariTaskEnabled $t.Path $t.Name $true }
        }
    }
    foreach ($s in $UpdateModeServices) {
        try { Invoke-AkariServiceControl $s.Name 'Start' } catch { }
    }
}

function Disable-UpdateModeServices {
    foreach ($s in $UpdateModeServices) {
        Set-AkariServiceStart $s.Name 'Disabled'
        try { Invoke-AkariServiceControl $s.Name 'Stop' } catch { }
    }
    foreach ($folder in $UpdateModeTaskFolders) {
        $tasks = try { @(Get-AkariTasks $folder) } catch { @() }
        foreach ($t in $tasks) {
            if ($t.Enabled) { Set-AkariTaskEnabled $t.Path $t.Name $false }
        }
    }
}

# a pause whose expiry has not passed
function Test-UpdatePaused {
    $end = Get-AkariRegValue $UpdateModeUx 'PauseUpdatesExpiryTime'
    if (-not $end) { return $false }
    try { [datetime]::Parse($end).ToUniversalTime() -gt (Get-Date).ToUniversalTime() } catch { $false }
}

# the pick this PC is on: Paused, SecurityOnly, NotifyOnly, Off, Default, or $null (a mix, or values set elsewhere)
function Get-UpdateMode {
    $disabled = @($UpdateModeServices | Where-Object { (Get-AkariRegValue "$AkariServicesRoot\$($_.Name)" 'Start') -eq 4 }).Count
    if ($disabled -eq $UpdateModeServices.Count) { return 'Off' }
    if ($disabled -gt 0) { return $null }
    $end = Get-AkariRegValue $UpdateModeUx 'PauseUpdatesExpiryTime'
    $expiredPause = $false
    if ($end) {
        try { if ([datetime]::Parse($end).ToUniversalTime() -gt (Get-Date).ToUniversalTime()) { return 'Paused' } else { $expiredPause = $true } } catch { }
    }
    $au = Get-UpdateModePolicyValue 'AU' 'AUOptions'
    $defer = Get-AkariRegValue $UpdateModeUx 'DeferFeatureUpdates'
    if ($au -eq 2 -and $defer -eq 1) {
        $featDays = Get-AkariRegValue $UpdateModeUx 'DeferFeatureUpdatesPeriodInDays'
        $qual = Get-AkariRegValue $UpdateModeUx 'DeferQualityUpdates'
        $qualDays = Get-AkariRegValue $UpdateModeUx 'DeferQualityUpdatesPeriodInDays'
        $branch = Get-AkariRegValue $UpdateModeUx 'BranchReadinessLevel'
        if ($featDays -eq 365 -and $qual -eq 1 -and $qualDays -eq 7 -and $branch -eq 20) { return 'SecurityOnly' }
        return $null
    }
    if ($au -eq 2) { return 'NotifyOnly' }
    if (Test-UpdateModeClean) { return 'Default' }
    # a pause that has ended, with nothing else set, is back to Windows default
    if ($expiredPause -and $null -eq (Get-UpdateModePolicyValue '' 'DeferFeatureUpdates') -and $null -eq (Get-UpdateModePolicyValue '' 'DeferQualityUpdates') -and $null -eq $defer) { return 'Default' }
    return $null
}

# Paused, SecurityOnly, NotifyOnly, Off or Default
function Set-UpdateMode([string]$Mode) {
    if ($Mode -notin 'Default', 'Paused', 'SecurityOnly', 'NotifyOnly', 'Off') { throw "unknown value $Mode" }
    Clear-UpdateModeValues
    if ($Mode -eq 'Off') {
        Disable-UpdateModeServices
        Set-UpdateModePolicyValue '' 'DoNotConnectToWindowsUpdateInternetLocations' 1
        Set-UpdateModePolicyValue '' 'UpdateServiceUrlAlternate' 'http://127.0.0.1' 'String'
        Set-UpdateModePolicyValue '' 'WUServer' 'http://127.0.0.1' 'String'
        Set-UpdateModePolicyValue '' 'WUStatusServer' 'http://127.0.0.1' 'String'
        Set-UpdateModePolicyValue '' 'SetDisableUXWUAccess' 1
        Set-UpdateModePolicyValue 'AU' 'NoAutoUpdate' 1
        Set-UpdateModePolicyValue 'AU' 'UseWUServer' 1
        Set-UpdateModePolicyValue 'AU' 'AUOptions' 1
        return
    }
    Restore-UpdateModeServices
    switch ($Mode) {
        'Paused' {
            $now = (Get-Date).ToUniversalTime()
            $start = $now.ToString('yyyy-MM-ddTHH:mm:ssZ')
            $end = $now.AddDays(365).ToString('yyyy-MM-ddTHH:mm:ssZ')
            foreach ($n in 'PauseFeatureUpdatesStartTime', 'PauseQualityUpdatesStartTime', 'PauseUpdatesStartTime') { Set-Reg $UpdateModeUx $n $start 'String' }
            foreach ($n in 'PauseFeatureUpdatesEndTime', 'PauseQualityUpdatesEndTime', 'PauseUpdatesExpiryTime') { Set-Reg $UpdateModeUx $n $end 'String' }
            foreach ($n in 'PausedQualityDate', 'PausedFeatureDate') { Set-Reg $UpdateModeUx $n $start 'String' }
            foreach ($n in 'PausedFeatureStatus', 'PausedQualityStatus') { Set-Reg $UpdateModeUx $n 1 }
            Set-Reg $UpdateModeUx 'FlightSettingsMaxPauseDays' 365
        }
        'SecurityOnly' {
            Set-UpdateModePolicyValue 'AU' 'AUOptions' 2
            Set-Reg $UpdateModeUx 'BranchReadinessLevel' 20
            Set-Reg $UpdateModeUx 'DeferFeatureUpdates' 1
            Set-Reg $UpdateModeUx 'DeferFeatureUpdatesPeriodInDays' 365
            Set-Reg $UpdateModeUx 'DeferQualityUpdates' 1
            Set-Reg $UpdateModeUx 'DeferQualityUpdatesPeriodInDays' 7
        }
        'NotifyOnly' {
            Set-UpdateModePolicyValue 'AU' 'AUOptions' 2
        }
    }
}
