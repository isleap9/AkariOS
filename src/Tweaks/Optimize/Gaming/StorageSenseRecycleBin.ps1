# Storage Sense Recycle Bin cleanup (Enable 08, Days 256).
@{
    Id          = 'gaming-storage-sense-recycle-bin'
    Name        = 'Storage Sense: Recycle Bin'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Deletes files that have stayed in the Recycle Bin longer than the chosen number of days.'
    Choices     = @(
        @{ Value = 'Never'; Label = 'Never' }
        @{ Value = '1 day'; Label = '1 day' }
        @{ Value = '14 days'; Label = '14 days' }
        @{ Value = '30 days'; Label = '30 days' }
        @{ Value = '60 days'; Label = '60 days' }
    )
    Recommended = '14 days'
    Default     = '30 days'
    Value       = {
        $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'
        $e = Get-AkariRegValue $p '08'; $d = Get-AkariRegValue $p '256'
        if ($e -eq 0) { if ($null -eq $d -or $d -eq 0) { 'Never' } else { $null } }
        elseif ($null -eq $e -or $e -eq 1) { if ($null -eq $d) { '30 days' } else { "$d days" } }
        else { $null }
    }
    Apply       = {
        $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'
        if ($AkariValue -eq 'Never') { Set-Reg $p '08' 0 'DWord'; Set-Reg $p '256' 0 'DWord' }
        else { $d = [int](($AkariValue -replace ' days?','')); Set-Reg $p '08' 1 'DWord'; Set-Reg $p '256' $d 'DWord' }
    }
    Revert      = { $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'; Remove-Reg $p '08'; Remove-Reg $p '256' }
}