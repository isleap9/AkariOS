# From the native app (ADR 0014, N7). From Microsoft's policy documentation (Policy CSP ADMX_WPN, NoToastNotification "Turn off toast notifications": Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications\NoToastApplicationNotification); missing (Windows' default) = notifications allowed.
@{
    Id          = 'notifications-no-toasts-policy'
    Name        = 'Block app notifications by policy'
    Section     = 'Customize'
    Category    = 'Notifications'
    Risk        = 'Safe'
    Guided      = $false
    Requires    = 'Pro'
    Description = 'Apps can''t show notification pop-ups, and Settings can''t turn them back on. Windows'' own alerts still show. Pro and up.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications'; Name = 'NoToastApplicationNotification'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
