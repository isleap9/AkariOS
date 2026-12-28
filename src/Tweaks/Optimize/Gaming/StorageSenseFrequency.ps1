# Storage Sense schedule (2048): 1 daily, 7 weekly, 30 monthly, 0 when free disk space is low.
@{
    Id          = 'gaming-storage-sense-frequency'
    Name        = 'Storage Sense schedule'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How often Storage Sense runs its cleanup: daily, weekly, monthly, or only when free disk space gets low.'
    Choices     = @(
        @{ Value = 'Daily'; Label = 'Daily' }
        @{ Value = 'Weekly'; Label = 'Weekly' }
        @{ Value = 'Monthly'; Label = 'Monthly' }
        @{ Value = 'WhenLow'; Label = 'When free disk space is low' }
    )
    Recommended = 'Weekly'
    Default     = 'WhenLow'
    Value       = { $v = Get-AkariRegValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '2048'; switch ($v) { $null { 'WhenLow' } 0 { 'WhenLow' } 1 { 'Daily' } 7 { 'Weekly' } 30 { 'Monthly' } default { $null } } }
    Apply       = { $v = switch ($AkariValue) { 'Daily' { 1 } 'Weekly' { 7 } 'Monthly' { 30 } default { 0 } }; Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '2048' $v 'DWord' }
    Revert      = { Remove-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '2048' }
}