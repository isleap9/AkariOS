# Performance Options > Visual Effects: "Save taskbar thumbnail previews". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-save-thumbnails'
    Name        = 'Save taskbar thumbnail previews'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Keeps the last picture of a minimized window for its taskbar thumbnail, at the cost of some memory. Windows leaves it off, as AkariOS does.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\DWM'; Name = 'AlwaysHibernateThumbnails'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
