# From the native app. Values from Microsoft's Multimedia Class Scheduler documentation (through Akari Dash); the defaults are
# what Windows 11 ships (read on build 26300).
@{
    Id          = 'gaming-games-priority'
    Name        = 'Higher priority for games'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Reboot      = $true
    Description = 'The Multimedia Class Scheduler favours games that ask it for CPU time and disk access. Games that never ask are not affected.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games'; Name = 'Priority'; Type = 'DWord'; Value = 6; Default = 2 }
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games'; Name = 'Scheduling Category'; Type = 'String'; Value = 'High'; Default = 'Medium' }
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games'; Name = 'SFIO Priority'; Type = 'String'; Value = 'High'; Default = 'Normal' }
    )
}
