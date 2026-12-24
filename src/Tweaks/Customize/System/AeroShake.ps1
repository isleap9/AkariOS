# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# AeroShaking: turns off "shake a window to minimize the rest" (Aero Shake).
@{
    Id          = 'system-aero-shake-off'
    Name        = 'Turn off shake-to-minimize'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Turns off Aero Shake: dragging a window by its title bar and shaking it no longer minimizes every other open window.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'DisallowShaking'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
