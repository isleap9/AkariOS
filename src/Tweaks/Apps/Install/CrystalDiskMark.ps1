# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "crystaldiskmark".
@{
    Id          = 'install-crystaldiskmark'
    Name        = 'CrystalDiskMark'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'System tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Benchmarks drive sequential and random read/write speeds.'
    Winget      = 'CrystalDewWorld.CrystalDiskMark'
}
