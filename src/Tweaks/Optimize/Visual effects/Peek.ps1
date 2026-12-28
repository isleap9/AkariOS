# Performance Options > Visual Effects: "Enable Peek". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-peek-off'
    Name        = 'Enable Peek'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Explorer    = $true
    Description = 'Enables Peek: pointing at the far right of the taskbar or at a window thumbnail makes the other windows see-through.''s thumbnail no longer turns the other windows see-through.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\DWM'; Name = 'EnableAeroPeek'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
