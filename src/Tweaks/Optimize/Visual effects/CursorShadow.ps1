# Performance Options > Visual Effects: "Show shadows under mouse pointer". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-cursor-shadow-off'
    Name        = 'No pointer shadow'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Turns off the mouse pointer drop shadow. The pointer is drawn flatter without a shadow; takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,20'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
