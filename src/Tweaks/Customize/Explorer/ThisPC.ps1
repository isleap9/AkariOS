# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-desktop-this-pc'
    Name        = 'Show the This PC icon on the desktop'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows the This PC icon on the desktop by resetting its desktop icon visibility entries.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel'; Name = '{20D04FE0-3AEA-1069-A2D8-08002B30309D}'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu'; Name = '{20D04FE0-3AEA-1069-A2D8-08002B30309D}'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
