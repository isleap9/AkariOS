# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-open-shell'
    Name        = 'Open-Shell'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Caution'
    Description = 'A classic Start menu in place of Windows'' own. Changes how Start works.'
    Winget      = 'Open-Shell.Open-Shell-Menu'
}
