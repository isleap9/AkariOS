# Performance Options > Visual Effects: "Animate windows when minimizing and maximizing". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-minimize-animation-off'
    Name        = 'Animate windows when minimizing and maximizing'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Animates windows when minimizing and maximizing instead of opening, minimizing and maximizing instantly. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop\WindowMetrics'; Name = 'MinAnimate'; Type = 'String'; Value = '0'; Default = '1' }
    )
}
