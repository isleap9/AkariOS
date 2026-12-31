# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
@{
    Id          = 'lite-xbox'
    Name        = 'Lite: Xbox and Game Bar settings'
    Section     = 'OneClick'
    Category    = 'Lite'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Game DVR, Game Bar policy and Game Bar protocol handlers.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR'; Name = 'AppCaptureEnabled'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\System\GameConfigStore'; Name = 'GameDVR_Enabled'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\GameDVR'; Name = 'AllowGameDVR'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebar'; Name = '(default)'; Type = 'String'; Value = 'URL:ms-gamebar'; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebar'; Name = 'URL Protocol'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebar'; Name = 'NoOpenWith'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebar\shell\open\command'; Name = '(default)'; Type = 'String'; Value = '%SystemRoot%\System32\systray.exe'; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebarservices'; Name = '(default)'; Type = 'String'; Value = 'URL:ms-gamebarservices'; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebarservices'; Name = 'URL Protocol'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebarservices'; Name = 'NoOpenWith'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamebarservices\shell\open\command'; Name = '(default)'; Type = 'String'; Value = '%SystemRoot%\System32\systray.exe'; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamingoverlay'; Name = '(default)'; Type = 'String'; Value = 'URL:ms-gamingoverlay'; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamingoverlay'; Name = 'URL Protocol'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamingoverlay'; Name = 'NoOpenWith'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Classes\ms-gamingoverlay\shell\open\command'; Name = '(default)'; Type = 'String'; Value = '%SystemRoot%\System32\systray.exe'; Default = $null }
    )
}
