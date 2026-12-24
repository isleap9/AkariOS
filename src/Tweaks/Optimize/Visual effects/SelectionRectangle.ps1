# Performance Options > Visual Effects: "Show translucent selection rectangle". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-selection-rectangle-off'
    Name        = 'Plain selection rectangle'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Explorer    = $true
    Description = 'Makes the mouse selection rectangle in File Explorer a dotted outline instead of the translucent blue box.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ListviewAlphaSelect'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
