# From the native app (ADR 0014, N7). From Microsoft's policy documentation (Policy CSP Start, AlwaysShowNotificationIcon "Show notification bell icon": Software\Policies\Microsoft\Windows\Explorer, 1 = show); missing (Windows' default) = the bell only when there are notifications.
@{
    Id          = 'notifications-always-show-bell'
    Name        = 'Always show the notification bell'
    Section     = 'Customize'
    Category    = 'Notifications'
    Risk        = 'Safe'
    Guided      = $false
    Requires    = 'Win11'
    Reboot      = $true
    Description = 'The bell next to the clock stays on the taskbar, even with no new notifications. Takes effect after a restart.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\Windows\Explorer'; Name = 'AlwaysShowNotificationIcon'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
