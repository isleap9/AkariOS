# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From the native app (ADR 0014, N3b): from Akari-Tool's app list (what exists only); winget id checked with winget show, 2026-12-05.
@{
    Id          = 'install-teracopy'
    Name        = 'TeraCopy'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Files & disks'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Copies and moves files faster than Explorer, checks them after, and can pause.'
    Winget      = 'CodeSector.TeraCopy'
}
