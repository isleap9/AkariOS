# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-inkscape'
    Name        = 'Inkscape'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Media'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Open-source vector graphics editor for SVG illustration and design.'
    Winget      = 'Inkscape.Inkscape'
}
