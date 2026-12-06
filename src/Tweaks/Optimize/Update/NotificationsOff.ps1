# From the native app (ADR 0014, N7). From Microsoft's policy documentation (Policy CSP Update, UpdateNotificationLevel "Display options for update notifications": Software\Policies\Microsoft\Windows\WindowsUpdate SetUpdateNotificationLevel = 1 with UpdateNotificationLevel 1 = all notifications off but restart warnings); missing (Windows' default) = Windows' usual notifications.
@{
    Id          = 'update-notifications-off'
    Name        = 'No Windows Update notifications'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Requires    = 'Pro'
    Description = 'Windows Update stops showing notifications, but still warns you before it restarts the PC. Updates still download and install. Pro and up.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'; Name = 'SetUpdateNotificationLevel'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'; Name = 'UpdateNotificationLevel'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
