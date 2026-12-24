# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-no-badges'
    Name        = 'No taskbar app badges'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Stops taskbar app icons from showing notification count badges on top of the icon.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarBadges'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
