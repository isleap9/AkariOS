# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-nav-show-libraries'
    Name        = 'Show Libraries in the navigation pane'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Pins Libraries as a top-level item in the File Explorer navigation pane, with Documents, Pictures, Music and Videos inside.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Classes\CLSID\{031E4825-7B94-4dc3-B131-E946B44C8DD5}'; Name = 'System.IsPinnedToNameSpaceTree'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\NonEnum'; Name = '{031E4825-7B94-4dc3-B131-E946B44C8DD5}'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{031E4825-7B94-4dc3-B131-E946B44C8DD5}'; Name = 'HiddenByDefault'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
