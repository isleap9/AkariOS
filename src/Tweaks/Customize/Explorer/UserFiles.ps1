# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-desktop-user-files'
    Name        = 'Show the user files icon on the desktop'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows the user files folder icon on the desktop; your personal folders stay in the same place on disk.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel'; Name = '{59031A47-3F72-44A7-89C5-5595FE6B30EE}'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu'; Name = '{59031A47-3F72-44A7-89C5-5595FE6B30EE}'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
