# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'notifications-off'
    Name        = 'Notifications off'
    Section     = 'Customize'
    Category    = 'Notifications'
    Risk        = 'Caution'
    AkariOS     = $true
    Description = 'Turns off notification banners and sounds from apps and Windows. The notification center still collects notifications you can read later.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\PushNotifications'; Name = 'ToastEnabled'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
