# From the native app (ADR 0014, N7). From Sophia Script for Windows (MIT, farag2) XBOXGameTips (HKCU\Software\Microsoft\GameBar\ShowStartupPanel, Disable 0 / Enable 1); missing (Windows' default) = tips shown.
@{
    Id          = 'gaming-game-bar-tips-off'
    Name        = 'No Game Bar tips'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Stops the Xbox Game Bar from showing its tips and welcome panel when a game starts.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\GameBar'; Name = 'ShowStartupPanel'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
