# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
@{
    Id          = 'install-telegram'
    Name        = 'Telegram'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Communication'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Telegram Desktop messaging app with chats, channels and file sharing.'
    Winget      = 'Telegram.TelegramDesktop'
}
