# Performance Options > Visual Effects: "Smooth-scroll list boxes". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-smooth-scroll-off'
    Name        = 'No smooth scrolling in lists'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Lists jump by whole lines when scrolled instead of gliding. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '08'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
