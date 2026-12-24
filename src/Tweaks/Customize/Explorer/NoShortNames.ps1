# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-no-8dot3-names'
    Name        = 'No 8.3 short file names'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Stops NTFS from creating legacy 8.3 (MS-DOS-style) short names for new files and folders on every local volume.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem'; Name = 'NtfsDisable8dot3NameCreation'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
