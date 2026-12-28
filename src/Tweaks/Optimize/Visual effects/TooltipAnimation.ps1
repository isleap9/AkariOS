# Performance Options > Visual Effects: "Fade or slide ToolTips into view". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-tooltip-animation-off'
    Name        = 'Fade or slide ToolTips into view'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Fades or slides ToolTips into view when they appear instead of showing them at once. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,08'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' }
    )
}
