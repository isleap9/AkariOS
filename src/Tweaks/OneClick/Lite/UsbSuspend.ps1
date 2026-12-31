# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: acts on the plan in use now; Optimize > Power plan sets it back.
@{
    Id          = 'lite-usb-suspend'
    Name        = 'Lite: USB selective suspend off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s USB selective suspend setting.'
    Apply       = {
        # the plan in use: USB settings > USB selective suspend, plugged in
        Invoke-AkariPowerCfg /setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0
        Invoke-AkariPowerCfg /setactive SCHEME_CURRENT
    }
}
