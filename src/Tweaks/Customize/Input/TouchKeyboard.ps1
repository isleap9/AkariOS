# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'input-touch-keyboard'
    Name        = 'No touch keyboard'
    Section     = 'Customize'
    Category    = 'Input'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off the touch keyboard and its taskbar button, so it never pops up automatically on a PC with a physical keyboard.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\TabletTip\1.7'; Name = 'TouchKeyboardTapInvoke'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\TabletTip\1.7'; Name = 'TipbandDesiredVisibility'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
