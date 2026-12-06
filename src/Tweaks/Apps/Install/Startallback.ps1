# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-startallback'
    Name        = 'StartAllBack'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Caution'
    Description = 'Windows 10 style Start menu and taskbar on Windows 11. Paid after a trial; changes how Start and the taskbar work.'
    Winget      = 'StartIsBack.StartAllBack'
}
