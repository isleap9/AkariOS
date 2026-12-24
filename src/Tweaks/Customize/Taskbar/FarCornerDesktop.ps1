# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'taskbar-far-corner-desktop'
    Name        = 'Far corner shows the desktop'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Explorer    = $true
    Description = 'Lets a click on the far right edge of the taskbar show the desktop and minimize open windows, as older Windows versions did.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarSd'; Type = 'DWord'; Value = 1; Default = $null }
}
