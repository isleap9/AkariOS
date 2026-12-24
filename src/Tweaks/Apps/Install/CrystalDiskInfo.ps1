# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "crystaldiskinfo".
@{
    Id          = 'install-crystaldiskinfo'
    Name        = 'CrystalDiskInfo'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'System tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Reads S.M.A.R.T. health, temperature and usage data from drives.'
    Winget      = 'CrystalDewWorld.CrystalDiskInfo'
}
