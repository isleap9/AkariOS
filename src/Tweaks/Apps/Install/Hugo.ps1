# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "hugo".
@{
    Id          = 'install-hugo'
    Name        = 'Hugo'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Dev tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Static site generator written in Go that turns Markdown and templates into fast websites.'
    Winget      = 'Hugo.Hugo.Extended'
}
