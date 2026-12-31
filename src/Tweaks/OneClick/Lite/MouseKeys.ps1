# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
@{
    Id          = 'lite-mouse-keys'
    Name        = 'Lite: mouse and keyboard'
    Section     = 'OneClick'
    Category    = 'Lite'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s mouse acceleration, Sticky Keys and Num Lock settings.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Mouse'; Name = 'MouseSpeed'; Type = 'String'; Value = '0'; Default = '1' }
        @{ Path = 'HKCU:\Control Panel\Mouse'; Name = 'MouseThreshold1'; Type = 'String'; Value = '0'; Default = '6' }
        @{ Path = 'HKCU:\Control Panel\Mouse'; Name = 'MouseThreshold2'; Type = 'String'; Value = '0'; Default = '10' }
        @{ Path = 'HKCU:\Control Panel\Accessibility\StickyKeys'; Name = 'Flags'; Type = 'String'; Value = '506'; Default = '510' }
        @{ Path = 'HKCU:\Control Panel\Keyboard'; Name = 'InitialKeyboardIndicators'; Type = 'String'; Value = '0'; Default = '2147483648' }
    )
}
