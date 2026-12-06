# update-mode's helpers (UpdateMode.ps1, dot-sourced by its blocks): Windows Update in one pick. Paused writes what
# update-pause-one-year writes, Off what update-block-windows-update writes (both ported from FR33THY Ultimate);
# Security updates only is AkariOS': the feature update policy at its longest documented deferral (365 days), the
# monthly updates (they carry the security fixes) on time. Every pick first clears the others' values.
$UpdatePolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
$UpdateUx = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'
$UpdatePauseEnd = 'PauseUpdatesExpiryTime', 'PauseFeatureUpdatesEndTime', 'PauseQualityUpdatesEndTime'
$UpdatePauseStart = 'PauseUpdatesStartTime', 'PauseFeatureUpdatesStartTime', 'PauseQualityUpdatesStartTime'
# update-defer-policy's values too: Security updates only shares two of them, Windows default clears them all
$UpdateDeferNames = 'DeferFeatureUpdates', 'DeferFeatureUpdatesPeriodInDays', 'DeferQualityUpdates', 'DeferQualityUpdatesPeriodInDays', 'ExcludeUpdateClassifications'

function Get-UpdateBlockRows {
    @(
        @{ Path = $UpdatePolicy; Name = 'DoNotConnectToWindowsUpdateInternetLocations'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = $UpdatePolicy; Name = 'UpdateServiceUrlAlternate'; Type = 'String'; Value = 'http://127.0.0.1'; Default = $null }
        @{ Path = $UpdatePolicy; Name = 'WUServer'; Type = 'String'; Value = 'http://127.0.0.1'; Default = $null }
        @{ Path = $UpdatePolicy; Name = 'WUStatusServer'; Type = 'String'; Value = 'http://127.0.0.1'; Default = $null }
        @{ Path = $UpdatePolicy; Name = 'SetDisableUXWUAccess'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = "$UpdatePolicy\AU"; Name = 'NoAutoUpdate'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = "$UpdatePolicy\AU"; Name = 'UseWUServer'; Type = 'DWord'; Value = 1; Default = $null }
    )
}

function Get-UpdateSecurityRows {
    @(
        @{ Path = $UpdatePolicy; Name = 'DeferFeatureUpdates'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = $UpdatePolicy; Name = 'DeferFeatureUpdatesPeriodInDays'; Type = 'DWord'; Value = 365; Default = $null }
    )
}

# a pause that hasn't ended; an end Windows can't read counts as no pause
function Test-UpdatePaused {
    $end = Get-AkariRegValue $UpdateUx 'PauseUpdatesExpiryTime'
    if (-not $end) { return $false }
    try { [datetime]::Parse($end).ToUniversalTime() -gt (Get-Date).ToUniversalTime() } catch { $false }
}

# the pick this PC is on: Paused, SecurityOnly, Off, Default, or $null (a mix, or values set by hand or another tool)
function Get-UpdateMode {
    $block = Get-AkariRegistryState (Get-UpdateBlockRows)
    $defer = @($UpdateDeferNames | Where-Object { $null -ne (Get-AkariRegValue $UpdatePolicy $_) })
    $paused = Test-UpdatePaused
    if ($block -eq 'Optimized' -and -not $defer.Count -and -not $paused) { return 'Off' }
    if ($block -ne 'Default') { return $null }
    if (-not $defer.Count) { if ($paused) { return 'Paused' } else { return 'Default' } }
    $security = @(Get-UpdateSecurityRows | ForEach-Object { $_.Name })
    if (-not $paused -and -not @($defer | Where-Object { $_ -notin $security }).Count -and (Get-AkariRegistryState (Get-UpdateSecurityRows)) -eq 'Optimized') { return 'SecurityOnly' }
    $null
}

function Set-UpdateMode([string]$Mode) {
    if ($Mode -notin 'Paused', 'SecurityOnly', 'Off', 'Default') { throw "unknown value $Mode" }
    # group policies: Home ignores them, so it would look done and change nothing
    if ($Mode -in 'SecurityOnly', 'Off' -and (Test-AkariRequirement @{ Requires = 'Pro' })) { throw 'needs Windows Pro or higher: Home ignores update policies' }
    Invoke-AkariRegistry (Get-UpdateBlockRows) Revert
    foreach ($n in $UpdateDeferNames) { Remove-Reg $UpdatePolicy $n }
    foreach ($n in @($UpdatePauseEnd) + @($UpdatePauseStart)) { Remove-Reg $UpdateUx $n }
    switch ($Mode) {
        'Paused' {
            $now = (Get-Date).ToUniversalTime()
            $start = $now.ToString('yyyy-MM-ddTHH:mm:ssZ'); $end = $now.AddDays(365).ToString('yyyy-MM-ddTHH:mm:ssZ')
            foreach ($n in $UpdatePauseEnd) { Set-Reg $UpdateUx $n $end 'String' }
            foreach ($n in $UpdatePauseStart) { Set-Reg $UpdateUx $n $start 'String' }
        }
        'SecurityOnly' { Invoke-AkariRegistry (Get-UpdateSecurityRows) Apply }
        'Off' { Invoke-AkariRegistry (Get-UpdateBlockRows) Apply }
    }
}
