# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-size'
    Name        = 'Small taskbar'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-24H2'
    Description = 'Makes the Windows 11 taskbar shorter by using smaller icons and buttons. Available on Windows 11 24H2 and newer.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarSize'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
