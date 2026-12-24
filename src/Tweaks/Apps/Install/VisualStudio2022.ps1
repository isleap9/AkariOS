# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "visualstudio2022".
@{
    Id          = 'install-visual-studio-2022'
    Name        = 'Visual Studio 2022 Community'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Dev tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Microsoft Visual Studio 2022, the full IDE for .NET and C++ development.'
    Winget      = 'Microsoft.VisualStudio.2022.Community'
}
