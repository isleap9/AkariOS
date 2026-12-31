# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: a list of services set once; Optimize > Advanced > Services changes each one back.
@{
    Id          = 'lite-xbox-services'
    Name        = 'Lite: Xbox services'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Xbox services turned off.'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Set-LiteServices ([ordered]@{ XblAuthManager = 'Disabled'; XblGameSave = 'Disabled'; XboxNetApiSvc = 'Disabled' })
    }
}
