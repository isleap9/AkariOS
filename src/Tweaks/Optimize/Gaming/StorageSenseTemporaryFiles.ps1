# Storage Sense temporary-files cleanup (04). Off (recommended) stops it; On enables it.
@{
    Id          = 'gaming-storage-sense-temporary-files'
    Name        = 'Storage Sense: temporary files'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Lets Storage Sense remove temporary system and app files during its cleanup runs. Off (recommended) stops it; On enables it when Storage Sense runs.'
    Choices     = @(
        @{ Value = 'Off'; Label = 'Off' }
        @{ Value = 'On'; Label = 'On' }
    )
    Recommended = 'Off'
    Default     = 'On'
    Value       = { $v = Get-AkariRegValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '04'; if ($null -eq $v -or $v -eq 1) { 'On' } elseif ($v -eq 0) { 'Off' } else { $null } }
    Apply       = { Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '04' $(if ($AkariValue -eq 'Off') { 0 } else { 1 }) 'DWord' }
    Revert      = { Remove-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy' '04' }
}