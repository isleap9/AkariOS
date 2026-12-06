# From the native app. Microsoft's DWM value OverlayMinFPS (through Akari Dash); missing is Windows' default.
@{
    Id          = 'display-overlay-min-fps-off'
    Name        = 'MPO without a minimum frame rate'
    Section     = 'Advanced'
    Category    = 'Display'
    Risk        = 'Caution'
    Requires    = 'Win11'
    Reboot      = $true
    Guided      = $false
    Description = 'Windows puts a game on an overlay plane (MPO) only while it runs fast enough. Off lets slow ones use it too, which some players use against stutter on Windows 11 24H2. It does nothing with MPO turned off.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\Dwm'; Name = 'OverlayMinFPS'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
