# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'input-no-print-screen-snipping'
    Name        = 'Print Screen copies the screen'
    Section     = 'Customize'
    Category    = 'Input'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Makes the Print Screen key copy the whole screen to the clipboard again instead of opening the Snipping Tool. Win+Shift+S still takes a snip.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Keyboard'; Name = 'PrintScreenKeyForSnippingEnabled'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
