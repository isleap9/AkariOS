# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "cursor".
@{
    Id          = 'install-cursor'
    Name        = 'Cursor'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Dev tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'AI-assisted code editor built on Visual Studio Code.'
    Winget      = 'Anysphere.Cursor'
}
