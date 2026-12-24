# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-taskbar-all-desktops'
    Name        = 'Show windows from every desktop on the taskbar'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-26H2'
    Description = 'The taskbar shows windows from every virtual desktop, not only the desktop currently in view. Windows 11 26H2.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'VirtualDesktopTaskbarFilter'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
