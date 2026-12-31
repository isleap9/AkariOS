# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
@{
    Id          = 'lite-clipboard-history'
    Name        = 'Lite: clipboard history off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s clipboard history setting.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'; Name = 'AllowClipboardHistory'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
