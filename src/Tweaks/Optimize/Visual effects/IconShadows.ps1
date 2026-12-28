# Performance Options > Visual Effects: "Use drop shadows for icon labels on the desktop". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-icon-shadows-off'
    Name        = 'Use drop shadows for icon labels on the desktop'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Explorer    = $true
    Description = 'Uses drop shadows for icon labels on the desktop instead of drawing the labels flat.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ListviewShadow'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
