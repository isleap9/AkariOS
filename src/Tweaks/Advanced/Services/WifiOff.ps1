# A quick toggle of AkariOS's own: the Wi-Fi service (Files\switches.psd1).
@{
    Id          = 'services-wifi-off'
    Name        = 'Wi-Fi off'
    Section     = 'Advanced'
    Category    = 'Services'
    Risk        = 'Caution'
    Guided      = $false
    Reboot      = $true
    Description = 'Turns off the Wi-Fi service, for a PC on a network cable.'
    Confirm     = 'Wi-Fi stops right away. If this PC is online over Wi-Fi it goes offline, and stays so until you switch this back. Turn Wi-Fi off?'
    Detect      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Get-SwitchState 'services-wifi-off' }
    Apply       = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Disable-Switch 'services-wifi-off' }
    Revert      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Restore-Switch 'services-wifi-off' }
}
