# Windows Update in one dropdown, for quick access: Paused writes the pause dates, FlightSettingsMaxPauseDays and the
# paused statuses (Home and Pro); Off disables the update services and tasks and writes the block policies (Home and
# Pro); Security updates only and Notify only write the WinMint-style policies and deferral values; Windows default
# clears the values and restores the services and tasks. Every pick first clears the others' values, so each mode is
# one state. update-defer-policy stays a separate Pro-only card for the 730-day deferral with excluded classifications.
# The file name starts with 0 so the dropdown comes first in its Category (file name order).
@{
    Id          = 'update-mode'
    Name        = 'Windows Update'
    Section     = 'Optimize'
    Category    = 'Update'
    Kind        = 'Choice'
    Risk        = 'Caution'
    AkariOS     = $true
    Description = 'How Windows Update behaves, in one place. Paused (AkariOS): updates wait for a year. Security updates only: the monthly security fixes come, feature updates wait 365 days and quality updates 7 days. Notify only: Windows Update checks and waits for you to start the download. Updates off: the update services and tasks stop and its Settings page is hidden, no security fixes until you switch it back. Windows default puts everything back. Needs a restart for some policies.'
    Choices     = @(
        @{ Value = 'Paused'; Label = 'Paused for a year (AkariOS)' }
        @{ Value = 'Default'; Label = 'As Windows ships it' }
        @{ Value = 'SecurityOnly'; Label = 'Security updates only' }
        @{ Value = 'NotifyOnly'; Label = 'Notify only (install when you choose)' }
        @{ Value = 'Off'; Label = 'Windows Update off' }
    )
    Recommended = 'Paused'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Get-UpdateMode }
    Apply       = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Set-UpdateMode $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Set-UpdateMode 'Default' }
}
