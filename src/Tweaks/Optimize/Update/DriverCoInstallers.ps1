# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\RegTweaks.txt "Disable co installers"; also WinMint's
# updates-driver-coinstallers. In Optimize > Update with the other Windows Update driver settings.
@{
    Id          = 'update-driver-coinstallers'
    Name        = 'No vendor installers with new devices'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Plugging in a mouse, headset or controller installs only its driver, not the vendor''s companion app (Razer Synapse, Logitech and the like).'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer'; Name = 'DisableCoInstallers'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
