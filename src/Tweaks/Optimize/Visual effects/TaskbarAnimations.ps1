# Performance Options > Visual Effects: "Animations in the taskbar". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-taskbar-animations-off'
    Name        = 'Animations in the taskbar'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Explorer    = $true
    Description = 'Animates taskbar buttons, thumbnails and previews instead of showing them at once.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarAnimations'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
