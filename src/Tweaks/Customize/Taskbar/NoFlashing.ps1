# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-no-flashing'
    Name        = 'No flashing taskbar buttons'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Stops taskbar buttons from flashing or highlighting when an app asks for attention; the app still gets your attention in its own window.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarFlashing'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
