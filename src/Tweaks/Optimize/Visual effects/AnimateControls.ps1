# Performance Options > Visual Effects: "Animate controls and elements inside windows". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-animate-controls-off'
    Name        = 'Animate controls and elements inside windows'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Animates controls and elements inside windows. AkariOS keeps it on; when off, buttons, scroll bars and other controls change at once instead of fading.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,00,00,00,02'; Value = '00,00,00,00,00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
