# Storage Sense Downloads cleanup (Enable 32, Days 512).
@{
    Id          = 'gaming-storage-sense-downloads'
    Name        = 'Storage Sense: Downloads folder'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Deletes files in the Downloads folder that have not been opened for longer than the chosen period.'
    Choices     = @(
        @{ Value = 'Never'; Label = 'Never' }
        @{ Value = '1 day'; Label = '1 day' }
        @{ Value = '14 days'; Label = '14 days' }
        @{ Value = '30 days'; Label = '30 days' }
        @{ Value = '60 days'; Label = '60 days' }
    )
    Recommended = 'Never'
    Default     = 'Never'
    Value       = {
        $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'
        $e = Get-AkariRegValue $p '32'; $d = Get-AkariRegValue $p '512'
        if ($null -eq $e -or $e -eq 0) { if ($null -eq $d -or $d -eq 0) { 'Never' } else { $null } }
        elseif ($e -eq 1) { if ($null -eq $d -or $d -eq 0) { 'Never' } else { "$d days" } }
        else { $null }
    }
    Apply       = {
        $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'
        if ($AkariValue -eq 'Never') { Set-Reg $p '32' 0 'DWord'; Set-Reg $p '512' 0 'DWord' }
        else { $d = [int](($AkariValue -replace ' days?','')); Set-Reg $p '32' 1 'DWord'; Set-Reg $p '512' $d 'DWord' }
    }
    Revert      = { $p = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy'; Remove-Reg $p '32'; Remove-Reg $p '512' }
}