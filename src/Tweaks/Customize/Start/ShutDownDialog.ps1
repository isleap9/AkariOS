# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'start-shut-down-dialog-default'
    Name        = 'Default choice in the Alt+F4 dialog'
    Section     = 'Customize'
    Category    = 'Start'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Which action is preselected in the classic Shut Down Windows dialog when you press Alt+F4 on the desktop.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'Start_PowerButtonAction'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 2; Label = 'Shut down' }
        @{ Value = 4; Label = 'Restart' }
        @{ Value = 16; Label = 'Sleep' }
        @{ Value = 1; Label = 'Sign out' }
        @{ Value = 256; Label = 'Switch user' }
    )
    Recommended = 2
    Default     = $null
}
