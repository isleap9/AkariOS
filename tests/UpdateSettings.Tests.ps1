$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$Tw = Join-Path $Root 'Tweaks'

# The merged Windows Update settings on Optimize > Update: Delivery Optimization Choice, Store auto-updates, driver
# updates, update notification level, and the driver co-installers Toggle. Every hive is redirected to
# HKCU:\Software\AkariTest\<guid>.

Describe 'Windows Update settings' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'System', 'Phases') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $tk = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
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
    $svc = "$tk\SERVICE\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings"
    $dpol = "$tk\HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization"
    $store = "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate"
    $storePol = "$tk\HKLM\SOFTWARE\Policies\Microsoft\WindowsStore"
    $ux = "$tk\HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"
    $pol = "$tk\HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
    $polHkcu = "$tk\HKCU\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
    $delivery = Load 'Optimize\Update\DeliveryOptimization.ps1'
    $storeT = Load 'Optimize\Update\StoreAutoUpdate.ps1'
    $drivers = Load 'Optimize\Update\DriverUpdates.ps1'
    $notify = Load 'Optimize\Update\NotificationLevel.ps1'
    $coinstallers = Load 'Optimize\Update\DriverCoInstallers.ps1'
    $defer = Load 'Optimize\Update\DeferUpdates.ps1'

    try {
        It 'Delivery Optimization is a 4-state Choice, Disabled recommended and default on a clean PC' {
            "$($delivery.Kind) $($delivery.Recommended) $($delivery.Default) $([bool]$delivery.AkariOS)" | Should Be 'Choice Disabled Default True'
            @($delivery.Choices | ForEach-Object { $_.Value }) -join ',' | Should Be 'Disabled,Default,LanOnly,LanAndInternet'
            Get-AkariChoiceValue $delivery | Should Be 'Default'
            Get-AkariState $delivery | Should Be 'Default'
        }
        It 'Delivery Optimization writes the service account setting and the policy; Revert removes both' {
            (Invoke-AkariTweak $delivery Apply 'Disabled').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $svc).DownloadMode)|$((Get-ItemProperty -LiteralPath $dpol).DODownloadMode)" | Should Be '99|99'
            Get-AkariChoiceValue $delivery | Should Be 'Disabled'
            Get-AkariState $delivery | Should Be 'Optimized'
            (Invoke-AkariTweak $delivery Apply 'LanOnly').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $svc).DownloadMode)|$((Get-ItemProperty -LiteralPath $dpol).DODownloadMode)" | Should Be '1|1'
            (Invoke-AkariTweak $delivery Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath $svc -ErrorAction SilentlyContinue).DownloadMode | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $dpol -ErrorAction SilentlyContinue).DODownloadMode | Should BeNullOrEmpty
            Get-AkariState $delivery | Should Be 'Default'
        }
        It 'Store updates writes the Store setting and the policy; Revert removes both' {
            (Invoke-AkariTweak $storeT Apply).Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $store).AutoDownload)|$((Get-ItemProperty -LiteralPath $storePol).AutoDownload)" | Should Be '2|2'
            Get-AkariState $storeT | Should Be 'Optimized'
            (Invoke-AkariTweak $storeT Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath $store -ErrorAction SilentlyContinue).AutoDownload | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $storePol -ErrorAction SilentlyContinue).AutoDownload | Should BeNullOrEmpty
            Get-AkariState $storeT | Should Be 'Default'
        }
        It 'No drivers writes the Home-safe rows and the Pro policy rows; Revert restores both' {
            (Invoke-AkariTweak $drivers Apply).Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata").PreventDeviceMetadataFromNetwork)|$((Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching").SearchOrderConfig)" | Should Be '1|0'
            "$((Get-ItemProperty -LiteralPath $pol).ExcludeWUDriversInQualityUpdate)|$((Get-ItemProperty -LiteralPath "$pol\AU").IncludeRecommendedUpdates)" | Should Be '1|0'
            Get-AkariState $drivers | Should Be 'Optimized'
            (Invoke-AkariTweak $drivers Revert).Outcome | Should Be 'Reverted'
            "$((Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata").PreventDeviceMetadataFromNetwork)|$((Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching").SearchOrderConfig)" | Should Be '0|1'
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).ExcludeWUDriversInQualityUpdate | Should BeNullOrEmpty
            Get-AkariState $drivers | Should Be 'Default'
        }
        It 'Update notifications has 3 states and writes the notification level policies' {
            "$($notify.Kind) $($notify.Recommended) $($notify.Default)" | Should Be 'Choice All All'
            @($notify.Choices | ForEach-Object { $_.Value }) -join ',' | Should Be 'All,NoNotifications,None'
            Get-AkariChoiceValue $notify | Should Be 'All'
            (Invoke-AkariTweak $notify Apply 'NoNotifications').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $pol).SetUpdateNotificationLevel)|$((Get-ItemProperty -LiteralPath $pol).UpdateNotificationLevel)|$((Get-ItemProperty -LiteralPath $pol).NoUpdateNotificationsDuringActiveHours)" | Should Be '1|1|0'
            Get-AkariChoiceValue $notify | Should Be 'NoNotifications'
            (Invoke-AkariTweak $notify Apply 'None').Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $pol).SetUpdateNotificationLevel)|$((Get-ItemProperty -LiteralPath $pol).UpdateNotificationLevel)" | Should Be '1|2'
            Get-AkariChoiceValue $notify | Should Be 'None'
            (Invoke-AkariTweak $notify Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).SetUpdateNotificationLevel | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).UpdateNotificationLevel | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $polHkcu -ErrorAction SilentlyContinue).SetUpdateNotificationLevel | Should BeNullOrEmpty
            Get-AkariChoiceValue $notify | Should Be 'All'
        }
        It 'No vendor installers is an Update Toggle that writes DisableCoInstallers' {
            "$($coinstallers.Kind) $($coinstallers.Section) $($coinstallers.Category)" | Should Be 'Toggle Optimize Update'
            (Invoke-AkariTweak $coinstallers Apply).Outcome | Should Be 'Applied'
            (Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer").DisableCoInstallers | Should Be 1
            Get-AkariState $coinstallers | Should Be 'Optimized'
            (Invoke-AkariTweak $coinstallers Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath "$tk\HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer" -ErrorAction SilentlyContinue).DisableCoInstallers | Should BeNullOrEmpty
            Get-AkariState $coinstallers | Should Be 'Default'
        }
        It 'Defer feature and quality updates is hybrid: writes both the group policies and the UX values' {
            "$($defer.Section) $($defer.Category) $($defer.Requires)" | Should Be 'Optimize Update '
            (Invoke-AkariTweak $defer Apply).Outcome | Should Be 'Applied'
            "$((Get-ItemProperty -LiteralPath $pol).DeferFeatureUpdates)|$((Get-ItemProperty -LiteralPath $pol).DeferFeatureUpdatesPeriodInDays)|$((Get-ItemProperty -LiteralPath $pol).DeferQualityUpdates)|$((Get-ItemProperty -LiteralPath $pol).DeferQualityUpdatesPeriodInDays)" | Should Be '1|730|1|730'
            "$((Get-ItemProperty -LiteralPath $ux).DeferFeatureUpdates)|$((Get-ItemProperty -LiteralPath $ux).DeferFeatureUpdatesPeriodInDays)|$((Get-ItemProperty -LiteralPath $ux).DeferQualityUpdates)|$((Get-ItemProperty -LiteralPath $ux).DeferQualityUpdatesPeriodInDays)" | Should Be '1|730|1|730'
            (Get-ItemProperty -LiteralPath $pol).ExcludeUpdateClassifications | Should Not BeNullOrEmpty
            Get-AkariState $defer | Should Be 'Optimized'
            (Invoke-AkariTweak $defer Revert).Outcome | Should Be 'Reverted'
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).DeferFeatureUpdates | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $pol -ErrorAction SilentlyContinue).ExcludeUpdateClassifications | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $ux -ErrorAction SilentlyContinue).DeferFeatureUpdates | Should BeNullOrEmpty
            (Get-ItemProperty -LiteralPath $ux -ErrorAction SilentlyContinue).DeferQualityUpdatesPeriodInDays | Should BeNullOrEmpty
            Get-AkariState $defer | Should Be 'Default'
        }
    } finally {
        Remove-Item -LiteralPath $tk -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Describe 'Windows Update reset (Tools > Fixes)' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'System', 'Phases') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    function Load($rel) { Import-AkariTweakFile (Join-Path $Tw $rel) $Tw }
    $t = Load 'Tools\Fixes\WindowsUpdateReset.ps1'
    Mock Write-Log { }
    Mock Set-AkariServiceStart { }
    Mock Stop-Service { }
    Mock Start-Service { }
    Mock Remove-AkariPaths { 0 }
    Mock Invoke-AkariExe { 0 }
    Mock Test-Path { $false }
    Mock Remove-Reg { }
    Mock Set-Reg { }
    Mock Get-AkariTasks {
        param($TaskPath)
        if ($TaskPath -eq '\Microsoft\Windows\UpdateOrchestrator\') { @([pscustomobject]@{ Path = $TaskPath; Name = 'Schedule Scan'; Enabled = $false }) }
        else { @([pscustomobject]@{ Path = $TaskPath; Name = 'Other'; Enabled = $true }) }
    }
    Mock Set-AkariTaskEnabled { }

    It 'clears the new mode values, restores the update services and turns the disabled update task back on' {
        (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Applied'
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings' -and $Name -eq 'PauseUpdatesExpiryTime' }
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings' -and $Name -eq 'RestartNotificationsAllowed2' }
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' -and $Name -eq 'WUServer' }
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' -and $Name -eq 'SetUpdateNotificationLevel' }
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -and $Name -eq 'AUOptions' }
        Assert-MockCalled Remove-Reg -Scope It -ParameterFilter { $Path -eq 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization' -and $Name -eq 'DODownloadMode' }
        Assert-MockCalled Set-AkariServiceStart -Scope It -ParameterFilter { $Name -eq 'UsoSvc' -and $StartType -eq 'Automatic' }
        Assert-MockCalled Set-AkariServiceStart -Scope It -ParameterFilter { $Name -eq 'WaaSMedicSvc' -and $StartType -eq 'Manual' }
        Assert-MockCalled Set-AkariTaskEnabled -Scope It -Exactly 1 -ParameterFilter { $TaskPath -eq '\Microsoft\Windows\UpdateOrchestrator\' -and $TaskName -eq 'Schedule Scan' -and $Enabled -eq $true }
    }
}
