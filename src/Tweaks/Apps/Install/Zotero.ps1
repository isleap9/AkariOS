# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "zotero".
@{
    Id          = 'install-zotero'
    Name        = 'Zotero'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Documents'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Reference manager for collecting, citing and building bibliographies in research.'
    Winget      = 'DigitalScholar.Zotero'
}
