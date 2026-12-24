# From the native app (ADR 0014, N6). From Sophia Script for Windows (MIT, farag2) SecondsInSystemClock (Explorer\Advanced\ShowSecondsInSystemClock, Show 1 / Hide 0); missing (Windows default) = no seconds.
@{
    Id          = 'taskbar-clock-seconds'
    Name        = 'Seconds in the taskbar clock'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Explorer    = $true
    Description = 'Shows seconds in the taskbar clock and in the date and time flyout. Uses slightly more power.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowSecondsInSystemClock'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
