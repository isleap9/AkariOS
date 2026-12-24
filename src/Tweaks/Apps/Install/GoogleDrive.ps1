# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "googledrive".
@{
    Id          = 'install-google-drive'
    Name        = 'Google Drive'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Utilities'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Google Drive desktop client for syncing and opening Drive files from Explorer.'
    Winget      = 'Google.GoogleDrive'
}
