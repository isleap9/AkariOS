# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: One-click Lite only; Windows Security has the switch to turn it back on.
@{
    Id          = 'lite-defender-samples'
    Name        = 'Lite: Defender sample submission off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Defender sample submission setting.'
    Apply       = {
        . "$AkariTweakDir\Files\Lite.ps1"
        Set-LiteRegistry @(
            @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows Defender\Spynet'; Name = 'SubmitSamplesConsent'; Type = 'DWord'; Value = 2; Default = $null }
        )
    }
}
