# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-onionshare'
    Name        = 'OnionShare'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Security'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Shares files and chats over Tor, with no server in between.'
    Winget      = 'OnionShare.OnionShare'
}
