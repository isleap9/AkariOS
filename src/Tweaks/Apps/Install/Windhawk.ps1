# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-windhawk'
    Name        = 'Windhawk'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Caution'
    Description = 'Mods for Windows and its programs, each one picked from a catalogue. Runs a background service.'
    Winget      = 'RamenSoftware.Windhawk'
}
