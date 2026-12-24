# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'sound-communications-do-nothing'
    Name        = 'Calls don''t lower other sounds'
    Section     = 'Customize'
    Category    = 'Sound'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Windows normally lowers other sounds by 80% when a call or voice chat is active. This keeps music and game volume at full level during calls.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Multimedia\Audio'; Name = 'UserDuckingPreference'; Type = 'DWord'; Value = 3; Default = $null }
    )
}
