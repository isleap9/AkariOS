# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-johns-background-switcher'
    Name        = 'John''s Background Switcher'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Changes the wallpaper on a timer from your folders or online photo sites.'
    Winget      = 'johnsadventures.JohnsBackgroundSwitcher'
}
