# Action: an installed app is removed with its own uninstaller; Akari has no Revert for it.
@{
    Id          = 'install-python'
    Name        = 'Python 3'
    Section     = 'Apps'
    Category    = 'Install'
    AppType     = 'Languages & SDKs'
    Kind        = 'Action'
    Button      = 'Install'
    Risk        = 'Safe'
    Description = 'Python 3.14 interpreter, pip and standard library for Windows.'
    Winget      = 'Python.Python.3.14'
}
