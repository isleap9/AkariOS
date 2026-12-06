# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-explorerpatcher'
    Name        = 'ExplorerPatcher'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Customization'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Caution'
    Description = 'Brings back the Windows 10 taskbar, Start menu and other old parts on Windows 11. Changes Explorer itself; Windows updates can break it for a while.'
    Winget      = 'valinet.ExplorerPatcher'
}
