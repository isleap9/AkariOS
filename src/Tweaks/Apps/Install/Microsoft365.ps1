# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-microsoft-365'
    Name        = 'Microsoft 365 Apps'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Caution'
    Description = 'Word, Excel, PowerPoint, Outlook and the other Office apps. Needs a paid Microsoft 365 plan.'
    Winget      = 'Microsoft.Office'
}
