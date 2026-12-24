# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "visualstudio2026".
@{
    Id          = 'install-visual-studio-2026'
    Name        = 'Visual Studio 2026 Community'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Dev tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Microsoft Visual Studio 2026, the current full IDE for Windows development.'
    Winget      = 'Microsoft.VisualStudio.Community'
}
