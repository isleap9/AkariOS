# A quick toggle of AkariOS's own: the print spooler (Files\switches.psd1).
@{
    Id          = 'services-printing-off'
    Name        = 'Printing off'
    Section     = 'Advanced'
    Category    = 'Services'
    Risk        = 'Caution'
    Guided      = $false
    Reboot      = $true
    Description = 'Turns off the print spooler: no printers, no Print to PDF.'
    Confirm     = 'Printing stops until you switch this back, Microsoft Print to PDF too. Turn printing off?'
    Detect      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Get-SwitchState 'services-printing-off' }
    Apply       = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Disable-Switch 'services-printing-off' }
    Revert      = { . "$AkariTweakDir\Files\ServiceSwitch.ps1"; Restore-Switch 'services-printing-off' }
}
