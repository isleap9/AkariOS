# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
@{
    Id          = 'install-rockstar-games'
    Name        = 'Rockstar Games Launcher'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Game launchers'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Rockstar Games launcher for installing and updating Rockstar titles.'
    Winget      = 'RockstarGames.Launcher'
}
