# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-alt-tab-all-desktops'
    Name        = 'Alt+Tab shows windows from every desktop'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-26H2'
    Description = 'Alt+Tab lists windows from every virtual desktop, not only the one currently in view. For Windows 11 26H2 and newer.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'VirtualDesktopAltTabFilter'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
