# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'privacy-find-my-device'
    Name        = 'Find my device off'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off Find My Device, so this PC no longer reports its location to your Microsoft account and can''t be located from account.microsoft.com.'
    Registry    = @(
        @{ Path = 'HKLM:\Software\Microsoft\MdmCommon\SettingValues'; Name = 'LocationSyncEnabled'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\FindMyDevice'; Name = 'AllowFindMyDevice'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
