# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
# From Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/applications.json "neovim".
@{
    Id          = 'install-neovim'
    Name        = 'Neovim'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Dev tools'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Vim-based text editor for the terminal and GUI.'
    Winget      = 'Neovim.Neovim'
}
