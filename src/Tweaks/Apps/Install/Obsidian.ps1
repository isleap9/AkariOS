# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "obsidian".
@{
    Id          = 'install-obsidian'
    Name        = 'Obsidian'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Local-first Markdown note-taking app with plugins and optional sync.'
    Winget      = 'Obsidian.Obsidian'
}
