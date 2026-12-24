# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
@{
    Id          = 'install-handbrake'
    Name        = 'HandBrake'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Media'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Open-source video transcoder with presets for common devices.'
    Winget      = 'HandBrake.HandBrake'
}
