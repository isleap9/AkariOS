# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "abdownloadmanager".
@{
    Id          = 'install-ab-download-manager'
    Name        = 'AB Download Manager'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Utilities'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Download manager that splits files into parts and resumes interrupted downloads.'
    Winget      = 'amir1376.ABDownloadManager'
}
