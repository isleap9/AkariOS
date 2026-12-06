# Ported from AkariOS-Ultimate (FR33THY Ultimate) 8 Advanced\17 Services: "Services: Off", Revert = its "Services:
# Default". Was the Off pick of advanced-services-off; its own Tweak so that only it needs Safe Mode: it turns off
# running core services (firewall, BFE, event log, SgrmBroker) Windows holds or puts back while it runs, and the network
# could drop halfway. Start types in Files\services.psd1, helpers in Files\ServiceRows.ps1 (shared with the Choice).
@{
    Id          = 'advanced-services-all-off'
    Name        = 'Most services off (FR33THY)'
    Section     = 'Advanced'
    Category    = 'Services'
    Risk        = 'Advanced'
    SafeMode    = $true
    Reboot      = $true
    Description = 'FR33THY''s "Services: Off": 216 services disabled or set to manual, among them Windows Update, Wi-Fi, Bluetooth, printing, file sharing, the firewall, the event log, Xbox and telemetry. Only for a dedicated gaming PC. Needs Safe Mode: Akari restarts into it and back. Switching it back puts Windows'' start types back.'
    Confirm     = 'This turns off Windows Update, Wi-Fi, Bluetooth, printing, file sharing and the firewall, among 216 services. Things that need them stop working until you switch it back. Akari restarts into Safe Mode and back to apply it. Select it anyway?'
    Detect      = {
        . "$AkariTweakDir\Files\ServiceRows.ps1"
        $p = Get-ServicePick
        if ($p -eq 'Off') { 'Optimized' } elseif ($p) { 'Default' } else { 'Custom' }
    }
    Apply       = { . "$AkariTweakDir\Files\ServiceRows.ps1"; Set-ServicePick 'Off' }
    Revert      = { . "$AkariTweakDir\Files\ServiceRows.ps1"; Set-ServicePick 'Default' }
}
