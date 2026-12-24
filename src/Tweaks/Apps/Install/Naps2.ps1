# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "naps2".
@{
    Id          = 'install-naps2'
    Name        = 'NAPS2'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Scans paper documents to PDF, with page editing and OCR support.'
    Winget      = 'Cyanfish.NAPS2'
}
