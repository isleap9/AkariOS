# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-desktop-control-panel'
    Name        = 'Show the Control Panel icon on the desktop'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows the Control Panel icon on the desktop again. The standard HideDesktopIcons entries are reset so it stays visible.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel'; Name = '{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\ClassicStartMenu'; Name = '{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
