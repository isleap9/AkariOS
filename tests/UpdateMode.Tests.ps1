$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$Tw = Join-Path $Root 'Tweaks'

# update-mode: Windows Update in one Choice (Paused, Default, SecurityOnly, NotifyOnly, Off). Every hive is redirected
# to HKCU:\Software\AkariTest\<guid>; services use a test services root and tasks are mocked. No real service, task or
# registry key changes.

Describe 'Windows Update Choice' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'System', 'Phases') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $tk = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $AkariServicesRoot = "$tk\Services"
    foreach ($s in @(@('wuauserv', 3), @('UsoSvc', 2), @('WaaSMedicSvc', 3))) {
        New-Item "$AkariServicesRoot\$($s[0])" -Force | Out-Null
        New-ItemProperty "$AkariServicesRoot\$($s[0])" -Name Start -Value $s[1] -PropertyType DWord -Force | Out-Null
    }
    function Load($rel) { Import-AkariTweakFile (Join-Path $Tw $rel) $Tw }
    function Resolve-AkariRegPath([string]$Path) {
        if ($Path.StartsWith($tk, [StringComparison]::OrdinalIgnoreCase)) { return $Path }
        if ($Path -match '^HKLM:\\(.*)$') { return "$tk\HKLM\$($Matches[1])" }
        if ($Path -match '^HKCU:\\(.*)$') { return "$tk\HKCU\$($Matches[1])" }
        if ($Path -match '^Registry::HKEY_USERS\\S-1-5-20\\(.*)$') { return "$tk\SERVICE\$($Matches[1])" }
        return $Path
    }
    Mock Get-AkariOSBuild { 26100 }
    Mock Get-AkariEdition { 'Professional' }
    Mock Invoke-AkariServiceControl { }
    $script:Tasks = @{}
    Mock Get-AkariTasks { param($TaskPath) if (-not $script:Tasks.ContainsKey($TaskPath)) { $script:Tasks[$TaskPath] = $true }; @([pscustomobject]@{ Path = $TaskPath; Name = 'TestTask'; Enabled = $script:Tasks[$TaskPath] }) }
    Mock Set-AkariTaskEnabled { param($TaskPath, $TaskName, $Enabled) $script:Tasks[$TaskPath] = [bool]$Enabled }
    $t = Load 'Optimize\Update\0UpdateMode.ps1'
    $pol = "$tk\HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
    $polHkcu = "$tk\HKCU\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
    $ux = "$tk\HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"

    try {
        It 'is a Choice in Optimize > Update, Paused recommended, AkariOS, the picks in the asked order' {
            "$($t.Id) $($t.Kind) $($t.Section) $($t.Category) $($t.Risk) $($t.Recommended) $($t.Default) AkariOS=$([bool]$t.AkariOS)" | Should Be 'update-mode Choice Optimize Update Caution Paused Default AkariOS=True'
            @($t.Choices | ForEach-Object { $_.Value }) -join ',' | Should Be 'Paused,Default,SecurityOnly,NotifyOnly,Off'
            $t.Requires | Should BeNullOrEmpty
        }
        It 'comes first in its Category, where Optimize and Guided list it' {
            $all = (Get-AkariTweaks $Tw).Tweaks
            @($all | Where-Object { $_.Section -eq 'Optimize' -and $_.Category -eq 'Update' })[0].Id | Should Be 'update-mode'
        }
        It 'reads Windows default on a clean PC' {
            Get-AkariChoiceValue $t | Should Be 'Default'
            Get-AkariState $t | Should Be 'Default'
        }
        It 'Paused writes a year of pause dates, max pause days and paused statuses' {
            (Invoke-AkariTweak $t Apply 'Paused').Outcome | Should Be 'Applied'
            $end = (Get-ItemProperty -LiteralPath $ux -Name PauseUpdatesExpiryTime).PauseUpdatesExpiryTime
            [datetime]::Parse($end).ToUniversalTime() | Should BeGreaterThan (Get-Date).ToUniversalTime().AddDays(364)
            $v = Get-ItemProperty -LiteralPath $ux
            "$($v.FlightSettingsMaxPauseDays)|$($v.PausedFeatureStatus)|$($v.PausedQualityStatus)" | Should Be '365|1|1'
            $v.PauseQualityUpdatesStartTime | Should Not BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'Paused'
            Get-AkariState $t | Should Be 'Optimized'
        }
        It 'Security updates only lifts the pause and writes the WinMint-style deferral values and AUOptions' {
            (Invoke-AkariTweak $t Apply 'SecurityOnly').Outcome | Should Be 'Applied'
            $v = Get-ItemProperty -LiteralPath $ux
            $v.PauseUpdatesExpiryTime | Should BeNullOrEmpty
            "$($v.BranchReadinessLevel)|$($v.DeferFeatureUpdates)|$($v.DeferFeatureUpdatesPeriodInDays)|$($v.DeferQualityUpdates)|$($v.DeferQualityUpdatesPeriodInDays)" | Should Be '20|1|365|1|7'
            (Get-ItemProperty -LiteralPath "$pol\AU" -Name AUOptions).AUOptions | Should Be 2
            (Get-ItemProperty -LiteralPath "$polHkcu\AU" -Name AUOptions).AUOptions | Should Be 2
            Get-AkariChoiceValue $t | Should Be 'SecurityOnly'
            Get-AkariState $t | Should Be 'Custom'
        }
        It 'Notify only writes AUOptions 2 without deferrals' {
            (Invoke-AkariTweak $t Apply 'NotifyOnly').Outcome | Should Be 'Applied'
            (Get-ItemProperty -LiteralPath "$pol\AU" -Name AUOptions).AUOptions | Should Be 2
            (Get-ItemProperty -LiteralPath $ux).DeferFeatureUpdates | Should BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'NotifyOnly'
            Get-AkariState $t | Should Be 'Custom'
        }
        It 'Off disables the three update services and the update tasks and writes the block policies' {
            (Invoke-AkariTweak $t Apply 'Off').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty "$AkariServicesRoot\wuauserv").Start)|$((Get-ItemProperty "$AkariServicesRoot\UsoSvc").Start)|$((Get-ItemProperty "$AkariServicesRoot\WaaSMedicSvc").Start)" | Should Be '4|4|4'
            @($script:Tasks.Values | Where-Object { $_ }).Count | Should Be 0
            Assert-MockCalled Set-AkariTaskEnabled -Exactly 5 -Scope It -ParameterFilter { $Enabled -eq $false }
            "$((Get-ItemProperty -LiteralPath $pol -Name WUServer).WUServer)|$((Get-ItemProperty -LiteralPath "$pol\AU" -Name NoAutoUpdate).NoAutoUpdate)|$((Get-ItemProperty -LiteralPath "$pol\AU" -Name UseWUServer).UseWUServer)|$((Get-ItemProperty -LiteralPath "$pol\AU" -Name AUOptions).AUOptions)" | Should Be 'http://127.0.0.1|1|1|1'
            Get-AkariChoiceValue $t | Should Be 'Off'
            Get-AkariState $t | Should Be 'Custom'
        }
        It 'Off works on Home too' {
            Mock Get-AkariEdition { 'Core' }
            (Invoke-AkariTweak $t Revert).Outcome | Should Be 'Reverted'
            (Invoke-AkariTweak $t Apply 'Off').Outcome | Should Be 'Applied'
            Get-AkariChoiceValue $t | Should Be 'Off'
        }
        It 'Paused after Off turns the services and tasks back on and clears the block policies' {
            Mock Get-AkariEdition { 'Professional' }
            (Invoke-AkariTweak $t Apply 'Paused').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty "$AkariServicesRoot\wuauserv").Start)|$((Get-ItemProperty "$AkariServicesRoot\UsoSvc").Start)|$((Get-ItemProperty "$AkariServicesRoot\WaaSMedicSvc").Start)" | Should Be '3|2|3'
            @($script:Tasks.Values | Where-Object { -not $_ }).Count | Should Be 0
            (Get-ItemProperty -LiteralPath "$pol\AU" -Name NoAutoUpdate -ErrorAction SilentlyContinue).NoAutoUpdate | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $ux).PauseUpdatesExpiryTime | Should Not BeNullOrEmpty
        }
        It 'Revert clears every pick and returns to Windows default' {
            (Invoke-AkariTweak $t Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath $ux -ErrorAction SilentlyContinue).PauseUpdatesExpiryTime | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $ux -ErrorAction SilentlyContinue).FlightSettingsMaxPauseDays | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath "$pol\AU" -ErrorAction SilentlyContinue).AUOptions | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).WUServer | Should BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'Default'
            Get-AkariState $t | Should Be 'Default'
        }
        It 'a mix (the 730-day deferral Toggle) is none of its picks, and Windows default clears it' {
            [void](Invoke-AkariTweak (Load 'Optimize\Update\DeferUpdates.ps1') Apply)
            Get-AkariChoiceValue $t | Should BeNullOrEmpty
            Get-AkariState $t | Should Be 'Custom'
            (Invoke-AkariTweak $t Apply 'Default').Outcome | Should Be 'Applied'
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).DeferQualityUpdatesPeriodInDays | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).ExcludeUpdateClassifications | Should BeNullOrEmpty
        }
        It 'an ended pause reads as Windows default' {
            New-Item -Path $ux -Force | Out-Null
            Set-ItemProperty -LiteralPath $ux -Name PauseUpdatesExpiryTime -Value '2020-01-01T00:00:00Z' -Type String
            Get-AkariChoiceValue $t | Should Be 'Default'
            Remove-ItemProperty -LiteralPath $ux -Name PauseUpdatesExpiryTime
        }
    } finally {
        Remove-Item -LiteralPath $tk -Recurse -Force -ErrorAction SilentlyContinue
    }
}
