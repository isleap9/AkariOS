# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-desktop-network'
    Name        = 'Show the Network icon on the desktop'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows the Network icon on the desktop so shared folders and nearby PCs open in one double-click.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel'; Name = '{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu'; Name = '{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
