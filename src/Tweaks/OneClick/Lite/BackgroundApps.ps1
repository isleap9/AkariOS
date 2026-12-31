# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
@{
    Id          = 'lite-background-apps'
    Name        = 'Lite: background apps off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Store app background permission.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy'; Name = 'LetAppsRunInBackground'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'; Name = 'GlobalUserDisabled'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
