# From the native app (ADR 0014, N7). From Sophia Script for Windows (MIT, farag2) RestartNotification (WindowsUpdate\UX\Settings\RestartNotificationsAllowed2, Show 1 / Hide 0); missing (Windows' default) = off.
@{
    Id          = 'update-restart-notification'
    Name        = 'Tell me when a restart is needed'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Description = 'Windows Update shows a notification when it needs a restart to finish an update, so it never surprises you.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'; Name = 'RestartNotificationsAllowed2'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
