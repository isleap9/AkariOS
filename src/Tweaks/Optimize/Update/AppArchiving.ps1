# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'update-no-app-archiving'
    Name        = 'No app archiving'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off automatic app archiving, so Windows does not archive rarely used Store apps to save space; they stay installed as they are.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Appx'; Name = 'AllowAutomaticAppArchiving'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
