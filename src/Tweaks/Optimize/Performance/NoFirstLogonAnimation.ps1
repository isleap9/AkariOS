# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# FirstLogonAnimation: the "Hi / We're getting things ready for you" animation the first time a user signs in.
@{
    Id          = 'performance-no-first-logon-animation'
    Name        = 'Skip the first sign-in animation'
    Section     = 'Optimize'
    Category    = 'Performance'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'A new user account goes straight to the desktop instead of the "Hi / We''re getting things ready for you" animation on its first sign-in.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'; Name = 'EnableFirstLogonAnimation'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
