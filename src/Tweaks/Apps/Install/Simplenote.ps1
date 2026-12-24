# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "simplenote".
@{
    Id          = 'install-simplenote'
    Name        = 'Simplenote'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Minimal note-taking app that syncs across devices.'
    Winget      = 'Automattic.Simplenote'
}
