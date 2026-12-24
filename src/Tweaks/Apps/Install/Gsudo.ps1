# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "gsudo".
@{
    Id          = 'install-gsudo'
    Name        = 'gsudo'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'System tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Run commands elevated from a terminal like sudo, including the sudo alias.'
    Winget      = 'gerardog.gsudo'
}
