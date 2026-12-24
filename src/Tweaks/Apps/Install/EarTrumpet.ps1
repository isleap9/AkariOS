# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "eartrumpet".
@{
    Id          = 'install-eartrumpet'
    Name        = 'EarTrumpet'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Media'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Adjusts volume separately for each app from the notification area.'
    Winget      = 'File-New-Project.EarTrumpet'
}
