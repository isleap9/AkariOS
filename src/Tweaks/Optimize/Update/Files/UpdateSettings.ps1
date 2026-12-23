# Helpers of the merged Windows Update settings (dot-sourced inside their blocks): the WinMint-style Delivery
# Optimization and Store update choices, the merged driver-update card (Home-safe rows plus Pro policies), the update
# notification level, and the driver co-installers card.

# ---- Delivery Optimization: the service account's own setting (Home-safe) plus the policy (Pro locks it)
$UpdateSettingsDeliveryService = 'Registry::HKEY_USERS\S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings'
$UpdateSettingsDeliveryPolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization'

function Get-UpdateDeliveryMode {
    $svc = Get-AkariRegValue $UpdateSettingsDeliveryService 'DownloadMode'
    $pol = Get-AkariRegValue $UpdateSettingsDeliveryPolicy 'DODownloadMode'
    if ($null -eq $svc -and $null -eq $pol) { return 'Default' }
    if ($null -ne $svc -and $null -ne $pol -and $svc -eq $pol) {
        switch ([int]$svc) {
            1 { return 'LanOnly' }
            3 { return 'LanAndInternet' }
            99 { return 'Disabled' }
        }
    }
    return $null
}

function Set-UpdateDeliveryMode([string]$Mode) {
    if ($Mode -notin 'Default', 'LanOnly', 'LanAndInternet', 'Disabled') { throw "unknown value $Mode" }
    if ($Mode -eq 'Default') {
        Remove-Reg $UpdateSettingsDeliveryService 'DownloadMode'
        Remove-Reg $UpdateSettingsDeliveryPolicy 'DODownloadMode'
        return
    }
    $v = switch ($Mode) { 'LanOnly' { 1 } 'LanAndInternet' { 3 } 'Disabled' { 99 } }
    Set-Reg $UpdateSettingsDeliveryService 'DownloadMode' $v 'DWord'
    Set-Reg $UpdateSettingsDeliveryPolicy 'DODownloadMode' $v 'DWord'
}

# ---- Microsoft Store app updates: the Store's own setting plus the policy
function Get-UpdateStoreRows {
    @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate'; Name = 'AutoDownload'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\WindowsStore'; Name = 'AutoDownload'; Type = 'DWord'; Value = 2; Default = $null }
    )
}

function Get-UpdateStoreState { Get-AkariRegistryState (Get-UpdateStoreRows) }
function Set-UpdateStore([bool]$On) {
    $rows = Get-UpdateStoreRows
    if ($On) { Invoke-AkariRegistry $rows Apply } else { Invoke-AkariRegistry $rows Revert }
}

# ---- Driver updates through Windows Update: Home-safe rows plus the Pro policy rows
function Get-UpdateDriverRows {
    @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata'; Name = 'PreventDeviceMetadataFromNetwork'; Type = 'DWord'; Value = 1; Default = 0 }
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching'; Name = 'SearchOrderConfig'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Device Metadata'; Name = 'PreventDeviceMetadataFromNetwork'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings'; Name = 'DisableSendGenericDriverNotFoundToWER'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings'; Name = 'DisableSendRequestAdditionalSoftwareToWER'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DriverSearching'; Name = 'SearchOrderConfig'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'; Name = 'SetAllowOptionalContent'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'; Name = 'AllowTemporaryEnterpriseFeatureControl'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'; Name = 'ExcludeWUDriversInQualityUpdate'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'; Name = 'IncludeRecommendedUpdates'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'; Name = 'EnableFeaturedSoftware'; Type = 'DWord'; Value = 0; Default = $null }
    )
}

function Get-UpdateDriverState { Get-AkariRegistryState (Get-UpdateDriverRows) }
function Set-UpdateDrivers([bool]$On) {
    $rows = Get-UpdateDriverRows
    if ($On) { Invoke-AkariRegistry $rows Apply } else { Invoke-AkariRegistry $rows Revert }
}

# ---- Update notifications: show all (Windows default), all but restart warnings, or none at all
$UpdateSettingsPolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
$UpdateSettingsHkcuPolicy = 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'

function Get-UpdateNotificationLevel {
    $set = Get-AkariRegValue $UpdateSettingsPolicy 'SetUpdateNotificationLevel'
    $lvl = Get-AkariRegValue $UpdateSettingsPolicy 'UpdateNotificationLevel'
    if ($null -eq $set -and $null -eq $lvl) { return 'All' }
    if ($set -eq 1 -and $lvl -eq 1) { return 'NoNotifications' }
    if ($set -eq 1 -and $lvl -eq 2) { return 'None' }
    return $null
}

function Set-UpdateNotificationLevel([string]$Mode) {
    if ($Mode -notin 'All', 'NoNotifications', 'None') { throw "unknown value $Mode" }
    Remove-Reg $UpdateSettingsHkcuPolicy 'SetUpdateNotificationLevel'
    if ($Mode -eq 'All') {
        foreach ($n in 'SetUpdateNotificationLevel', 'UpdateNotificationLevel', 'NoUpdateNotificationsDuringActiveHours') { Remove-Reg $UpdateSettingsPolicy $n }
        return
    }
    Set-Reg $UpdateSettingsPolicy 'SetUpdateNotificationLevel' 1
    Set-Reg $UpdateSettingsPolicy 'UpdateNotificationLevel' $(if ($Mode -eq 'None') { 2 } else { 1 })
    Set-Reg $UpdateSettingsPolicy 'NoUpdateNotificationsDuringActiveHours' 0
}
