# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-lively-wallpaper'
    Name        = 'Lively Wallpaper'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Videos, web pages and shaders as the desktop wallpaper; pauses during games.'
    Winget      = 'rocksdanister.LivelyWallpaper'
}
