# Performance Options > Visual Effects: "Slide open combo boxes". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-combo-animation-off'
    Name        = 'Drop-down lists open at once'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Drop-down lists appear at once instead of sliding open. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '04'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
