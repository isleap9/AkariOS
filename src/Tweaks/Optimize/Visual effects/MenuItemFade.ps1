# Performance Options > Visual Effects: "Fade out menu items after clicking". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-menu-fade-off'
    Name        = 'Fade out menu items after clicking'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Fades out menu items after a click instead of closing them at once. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,04'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
