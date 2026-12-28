# Desktop Window Manager composition effects off.
@{
    Id          = 'gaming-desktop-composition'
    Name        = 'Desktop composition effects'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Caution'
    Description = 'Turns off the visual effects managed by Desktop Window Manager. Can give a small gain on very old hardware, but turns off Aero effects and modern desktop composition.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\DWM'; Name = 'CompositionPolicy'; Type = 'DWord'; Value = 0; Default = $null }
    )
}