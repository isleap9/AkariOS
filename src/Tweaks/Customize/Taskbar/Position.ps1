# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-position'
    Name        = 'Taskbar edge'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-24H2'
    Description = 'Which edge of the screen holds the taskbar: bottom, top, left or right. Windows 11 24H2 and newer builds can move it.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarLocation'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 3; Label = 'Bottom' }
        @{ Value = 1; Label = 'Top' }
        @{ Value = 0; Label = 'Left' }
        @{ Value = 2; Label = 'Right' }
    )
    Recommended = 3
    Default     = $null
}
