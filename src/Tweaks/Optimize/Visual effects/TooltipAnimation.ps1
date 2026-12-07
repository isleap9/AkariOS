# Performance Options > Visual Effects: "Fade or slide ToolTips into view". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-tooltip-animation-off'
    Name        = 'Tooltips show at once'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Tooltips appear at once instead of fading or sliding in. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,08'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
