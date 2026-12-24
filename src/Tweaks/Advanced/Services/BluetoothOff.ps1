# A quick toggle of AkariOS's own: the Bluetooth services (Files\switches.psd1).
@{
    Id          = 'services-bluetooth-off'
    Name        = 'Bluetooth off'
    Section     = 'Advanced'
    Category    = 'Services'
    Risk        = 'Caution'
    Guided      = $false
    Reboot      = $true
    Description = 'Stops Bluetooth services from running and turns off Bluetooth, for a desktop PC that never uses wireless accessories.'
    Confirm     = 'Bluetooth mice, keyboards, controllers and headphones stop working until you switch this back. Turn Bluetooth off?'
    Detect      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Get-SwitchState 'services-bluetooth-off' }
    Apply       = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Disable-Switch 'services-bluetooth-off' }
    Revert      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Restore-Switch 'services-bluetooth-off' }
}
