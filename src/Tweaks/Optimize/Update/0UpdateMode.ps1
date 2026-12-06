# The file name starts with 0: a Category lists its Tweaks in file name order, and this dropdown goes first.
# Windows Update in one dropdown, for quick access: Paused = update-pause-one-year, Off = update-block-windows-update
# (both FR33THY Ultimate's), Security updates only = AkariOS' (Files\UpdateMode.ps1). Those Toggles stay as they are;
# this sets the same values, so each pick first clears the others. Not part of the AkariOS preset (it has the pause).
@{
    Id          = 'update-mode'
    Name        = 'Windows Update'
    Section     = 'Optimize'
    Category    = 'Update'
    Kind        = 'Choice'
    Risk        = 'Caution'
    Description = 'How Windows Update behaves, in one place. Paused (AkariOS): no updates for a year, security ones included. Security updates only: the monthly updates (they carry the security fixes) come as usual, the yearly Windows version waits a year. Windows Update off: nothing is downloaded and its Settings page is hidden, no security fixes until you switch it back. Security updates only and Off are group policies: Windows Pro or higher.'
    Choices     = @(
        @{ Value = 'Paused'; Label = 'Paused for a year (AkariOS)' }
        @{ Value = 'Default'; Label = 'As Windows ships it' }
        @{ Value = 'SecurityOnly'; Label = 'Security updates only (Pro)' }
        @{ Value = 'Off'; Label = 'Windows Update off (Pro)' }
    )
    Recommended = 'Paused'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Get-UpdateMode }
    Apply       = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Set-UpdateMode $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\UpdateMode.ps1"; Set-UpdateMode 'Default' }
}
