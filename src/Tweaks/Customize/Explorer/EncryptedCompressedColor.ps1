# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-encrypted-compressed-color'
    Name        = 'Colour encrypted and compressed files'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Shows encrypted NTFS files in green and compressed files and folders in blue in File Explorer.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowEncryptCompressedColor'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
