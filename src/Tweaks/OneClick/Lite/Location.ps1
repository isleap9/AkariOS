# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: the native step writes these without a State to go back to; the lite script has no undo.
@{
    Id          = 'lite-location'
    Name        = 'Lite: location off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s location consent, sensor, Maps settings and location service.'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Set-LiteRegistry @(
            @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location'; Name = 'Value'; Type = 'String'; Value = 'Deny'; Default = 'Allow' }
            @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Sensor\Overrides\{BFA794E4-F964-4FDB-90F6-51056BFE4B44}'; Name = 'SensorPermissionState'; Type = 'DWord'; Value = 0; Default = $null }
            @{ Path = 'HKLM:\SYSTEM\Maps'; Name = 'AutoUpdateEnabled'; Type = 'DWord'; Value = 0; Default = $null }
        )
        Set-LiteServices @{ lfsvc = 'Disabled' }
    }
}
