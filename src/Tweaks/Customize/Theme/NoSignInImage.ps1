# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\RegTweaks.txt "Disable lock screen image" (the
# "show the lock screen background picture on the sign-in screen" policy).
@{
    Id          = 'theme-no-sign-in-image'
    Name        = 'Plain colour sign-in screen'
    Section     = 'Customize'
    Category    = 'Theme'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Turns off the lock screen picture on the sign-in screen, so the sign-in screen uses the accent colour background instead.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'; Name = 'DisableLogonBackgroundImage'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
