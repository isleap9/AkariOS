# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: one task turned off once; Optimize > Advanced > Scheduled tasks turns it back on.
@{
    Id          = 'lite-xbox-tasks'
    Name        = 'Lite: Xbox task'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Xbox scheduled task turned off.'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Disable-LiteTasks @('\Microsoft\XblGameSave\XblGameSaveTask')
    }
}
