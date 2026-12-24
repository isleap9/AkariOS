@{
    Id          = 'disable-game-dvr'
    Name        = 'Disable Game DVR'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off Game DVR background recording so games are not recorded in the background; Game Bar screenshots and recording can still be enabled.'
    Registry    = @(
        @{ Path = 'HKCU:\System\GameConfigStore'; Name = 'GameDVR_Enabled'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
