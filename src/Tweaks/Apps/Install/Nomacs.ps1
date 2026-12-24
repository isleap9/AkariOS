# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "nomacs".
@{
    Id          = 'install-nomacs'
    Name        = 'nomacs'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Media'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Lightweight image viewer with basic editing and folder browsing.'
    Winget      = 'nomacs.nomacs'
}
