# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "protondrive".
@{
    Id          = 'install-proton-drive'
    Name        = 'Proton Drive'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Utilities'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Proton Drive desktop client for end-to-end encrypted cloud storage.'
    Winget      = 'Proton.ProtonDrive'
}
