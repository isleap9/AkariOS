# Performance Options > Visual Effects: "Smooth edges of screen fonts". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-font-smoothing-off'
    Name        = 'No font smoothing'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Text is drawn without ClearType''s smoothing: sharp, jagged edges, hard to read on most screens. AkariOS keeps it on. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'FontSmoothing'; Type = 'String'; Value = '0'; Default = '2' }
    )
}
