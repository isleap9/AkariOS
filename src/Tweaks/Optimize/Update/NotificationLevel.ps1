# Update notifications: WinMint's 3-state Choice over the Windows Update notification level policies.
@{
    Id          = 'update-notification-level'
    Name        = 'Update notifications'
    Section     = 'Optimize'
    Category    = 'Update'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How much Windows tells you about updates: show every notification (Windows default), hide all but restart warnings, or hide every update notification (restart warnings too). Group policies; Pro and higher read them.'
    Choices     = @(
        @{ Value = 'All'; Label = 'Show every update notification' }
        @{ Value = 'NoNotifications'; Label = 'Hide all but restart warnings' }
        @{ Value = 'None'; Label = 'Hide all update notifications (also restart warnings)' }
    )
    Recommended = 'All'
    Default     = 'All'
    Value       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Get-UpdateNotificationLevel }
    Apply       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateNotificationLevel $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateNotificationLevel 'All' }
}
