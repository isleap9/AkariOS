# Performance Options > Visual Effects: "Show translucent selection rectangle". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-selection-rectangle-off'
    Name        = 'Show translucent selection rectangle'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows a translucent selection rectangle when dragging to select files or items instead of a dotted outline. AkariOS keeps this on.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ListviewAlphaSelect'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
