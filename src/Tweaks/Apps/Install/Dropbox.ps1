# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "dropbox".
@{
    Id          = 'install-dropbox'
    Name        = 'Dropbox'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Utilities'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Dropbox cloud file sync and share client for Windows.'
    Winget      = 'Dropbox.Dropbox'
}
