# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
@{
    Id          = 'lite-show-files'
    Name        = 'Lite: file extensions and hidden files'
    Section     = 'OneClick'
    Category    = 'Lite'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'The lite setup script''s file extension and hidden file settings.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'HideFileExt'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'Hidden'; Type = 'DWord'; Value = 1; Default = 2 }
    )
}
