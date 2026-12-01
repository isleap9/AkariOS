# A quick toggle of AkariOS's own: Windows' own VPN services (Files\switches.psd1).
@{
    Id          = 'services-vpn-off'
    Name        = 'Windows VPN off'
    Section     = 'Advanced'
    Category    = 'Services'
    Risk        = 'Caution'
    Guided      = $false
    Reboot      = $true
    Description = 'Turns off the services behind Windows'' own VPN and dial-up connections. VPN apps with a driver of their own keep working.'
    Confirm     = 'VPN and dial-up connections made in Windows Settings stop working until you switch this back. Turn them off?'
    Detect      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Get-SwitchState 'services-vpn-off' }
    Apply       = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Disable-Switch 'services-vpn-off' }
    Revert      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Restore-Switch 'services-vpn-off' }
}
