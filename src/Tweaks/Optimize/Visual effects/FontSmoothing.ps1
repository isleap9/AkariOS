# Performance Options > Visual Effects: "Smooth edges of screen fonts". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-font-smoothing-off'
    Name        = 'Smooth edges of screen fonts'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Smooths the edges of screen fonts with ClearType. AkariOS keeps it on; when off, text has sharp, jagged edges. Takes effect after you sign out and back in.''s smoothing: sharp, jagged edges, hard to read on most screens. AkariOS keeps it on. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'FontSmoothing'; Type = 'String'; Value = '0'; Default = '2' }
    )
}
