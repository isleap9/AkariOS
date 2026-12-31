# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: a list of services set once; Optimize > Advanced > Services changes each one back.
@{
    Id          = 'lite-services'
    Name        = 'Lite: services'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s service startup types (the part it applies without asking).'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Set-LiteServices ([ordered]@{
            DiagTrack = 'Disabled'; dmwappushservice = 'Disabled'; RetailDemo = 'Disabled'; WMPNetworkSvc = 'Disabled'
            Fax = 'Disabled'; CscService = 'Disabled'; MapsBroker = 'Manual'; StorSvc = 'Manual'
        })
    }
}
