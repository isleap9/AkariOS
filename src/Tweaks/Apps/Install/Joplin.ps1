# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "joplin".
@{
    Id          = 'install-joplin'
    Name        = 'Joplin'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Open-source note-taking and to-do app with optional cloud sync.'
    Winget      = 'Joplin.Joplin'
}
