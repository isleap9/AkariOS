# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings (FR33THY's compact Start;
# AkariOS keeps the pins, so this is not part of the AkariOS setup).
@{
    Id          = 'start-hide-pinned-section'
    Name        = 'Hide the pinned section in Start'
    Section     = 'Customize'
    Category    = 'Start'
    Risk        = 'Safe'
    Requires    = 'Win11-24H2'
    Explorer    = $true
    Description = 'Hides the Pinned section of Start, so your pinned apps disappear from the Start page while All apps and Recent stay if their switches are on. Pair it with the Recent and All apps switches for any layout.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'ShowPinnedSection'; Type = 'DWord'; Value = 0; Default = $null }
}
