# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'region-set-time-zone-automatically'
    Name        = 'Set time zone automatically'
    Section     = 'Customize'
    Category    = 'Region'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Lets Windows detect and change the time zone from your location when you travel. Requires location services.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Services\tzautoupdate'; Name = 'Start'; Type = 'DWord'; Value = 3; Default = 4 }
    )
}
