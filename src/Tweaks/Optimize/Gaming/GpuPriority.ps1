# Game GPU priority: high (8) on Apply, the lower fallback (2) on Revert.
@{
    Id          = 'gaming-gpu-priority'
    Name        = 'Game GPU priority'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Reboot      = $true
    Description = 'Gives the Games task high GPU scheduling priority (8). Windows usually uses 8 already; reverting sets the lower fallback (2).'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games'; Name = 'GPU Priority'; Type = 'DWord'; Value = 8; Default = 2 }
    )
}