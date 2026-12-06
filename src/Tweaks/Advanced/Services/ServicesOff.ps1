# AkariOS (Recommended) = what One-click does to services (CDPUserSvc disabled, the rest left alone) and the print
# spooler on Manual; it undoes FR33THY's Off, Light or Manual where one was applied. One-click itself doesn't run this
# Tweak. FR33THY's "Services: Off" is its own Tweak, advanced-services-all-off, the only one that needs Safe Mode; these
# picks are services Windows lets an admin change while it runs, so no Safe Mode (Off applied reads as none of these,
# Custom). Light and Manual: ZOICWARE's "Disable Services" and "Set all Services to Manual"
# (https://github.com/zoicware/ZOICWARE, MIT). A Choice over Files\services.psd1 (helpers in Files\ServiceRows.ps1).
# The Services page lists it above every service on the PC, each with its own startup type (UI\ServicesPage.ps1).
# Some service keys are protected: TrustedInstaller first, then as admin, like FR33THY's .reg import.
@{
    Id          = 'advanced-services-off'
    Name        = 'Windows services'
    Section     = 'Advanced'
    Category    = 'Services'
    Kind        = 'Choice'
    Risk        = 'Advanced'
    Reboot      = $true
    Description = 'AkariOS: as One-click (Connected Devices Platform off, every other service left as it is) with the print spooler on Manual; undoes Light, Manual or FR33THY''s Off if one was applied. Light: ZOICWARE''s 31 (Bluetooth, printing, fax, smart cards, maps, diagnostics...). Manual: ZOICWARE''s, 38 automatic services set to start only when needed. FR33THY''s "Services: Off" is its own switch on this page, as it needs Safe Mode. Takes effect after a restart.'
    Confirm     = 'This sets the start types of Windows services. AkariOS only sets the print spooler to Manual and turns off Connected Devices Platform, as One-click, and undoes the other lists. Light turns off Bluetooth and printing; Manual sets 38 services to start only when needed. Select it anyway?'
    Choices     = @(
        @{ Value = 'AkariOS'; Label = 'AkariOS (as One-click, printing on Manual)' }
        @{ Value = 'Light'; Label = 'Bluetooth, printing and a few more off (ZOICWARE)' }
        @{ Value = 'Manual'; Label = 'Automatic services to manual (ZOICWARE)' }
        @{ Value = 'Default'; Label = 'As Windows ships them' }
    )
    Recommended = 'AkariOS'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\ServiceRows.ps1"; $p = Get-ServicePick; if ($p -ne 'Off') { $p } }
    Apply       = {
        # an old preset's Off: its own Tweak now, in Safe Mode
        if ($AkariValue -notin 'AkariOS', 'Light', 'Manual', 'Default') { throw "unknown value $AkariValue (FR33THY's Off is advanced-services-all-off)" }
        . "$AkariTweakDir\Files\ServiceRows.ps1"; Set-ServicePick $AkariValue
    }
    Revert      = { . "$AkariTweakDir\Files\ServiceRows.ps1"; Set-ServicePick 'Default' }
}
