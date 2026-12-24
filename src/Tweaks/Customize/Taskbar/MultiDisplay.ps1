# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-multi-display'
    Name        = 'Taskbar on every display'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows a taskbar on every connected monitor instead of only the primary display.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'MMTaskbarEnabled'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
