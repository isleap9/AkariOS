# Performance Options > Visual Effects: "Slide open combo boxes". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-combo-animation-off'
    Name        = 'Slide open combo boxes'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Slides open combo boxes when they appear instead of showing them at once. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '04'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
