# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: a list of tasks turned off once; Optimize > Advanced > Scheduled tasks turns each one back on.
@{
    Id          = 'lite-tasks'
    Name        = 'Lite: scheduled tasks'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s scheduled tasks turned off.'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Disable-LiteTasks @(
            '\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser'
            '\Microsoft\Windows\Customer Experience Improvement Program\Consolidator'
            '\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip'
            '\Microsoft\Windows\Autochk\Proxy'
            '\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector'
            '\Microsoft\Windows\Feedback\Siuf\DmClient'
            '\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload'
            '\Microsoft\Windows\Maps\MapsUpdateTask'
            '\Microsoft\Windows\Maps\MapsToastTask'
        )
    }
}
