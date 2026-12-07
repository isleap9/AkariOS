# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# SaveRestartableApps: whether Windows reopens the apps that were running when you sign back in.
@{
    Id          = 'system-no-reopen-apps'
    Name        = 'Don''t reopen apps after signing in'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Windows won''t automatically reopen the apps that were running before you signed out or restarted.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon'; Name = 'RestartApps'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
