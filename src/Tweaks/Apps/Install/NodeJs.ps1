# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
@{
    Id          = 'install-nodejs'
    Name        = 'Node.js LTS'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Languages & SDKs'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Node.js JavaScript runtime and npm package manager.'
    Winget      = 'OpenJS.NodeJS.LTS'
}
