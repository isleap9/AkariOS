# Performance Options > Visual Effects: "Show window contents while dragging". Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22
# Control Panel Settings, once part of performance-visual-effects; Files\Effects.psd1 repeats this row for that dropdown.
@{
    Id          = 'visual-drag-contents-off'
    Name        = 'Outline while dragging windows'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    AkariOS     = $true
    Description = 'Moving or resizing a window drags its outline; the window is drawn again where you let go. Takes effect after you sign out and back in.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'DragFullWindows'; Type = 'String'; Value = '0'; Default = '1' }
    )
}
