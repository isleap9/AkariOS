# From the native app (ADR 0014, N7). From Sophia Script for Windows (MIT, farag2) RestartDeviceAfterUpdate (WindowsUpdate\UX\Settings\IsExpedited, Enable 1 / Disable 0); missing (Windows' default) = off.
@{
    Id          = 'update-restart-asap'
    Name        = 'Restart as soon as possible for updates'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Windows restarts as soon as it can to finish an update, even during active hours, after warning you. Could restart in the middle of a game.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'; Name = 'IsExpedited'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
