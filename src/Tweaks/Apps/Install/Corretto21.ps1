# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "java21".
@{
    Id          = 'install-corretto-21'
    Name        = 'Amazon Corretto 21'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Languages & SDKs'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Amazon Corretto 21, an OpenJDK 21 long-term-support Java runtime and JDK.'
    Winget      = 'Amazon.Corretto.21.JDK'
}
