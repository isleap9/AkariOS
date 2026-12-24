# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'performance-maintenance-off'
    Name        = 'Automatic maintenance off'
    Section     = 'Optimize'
    Category    = 'Performance'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off automatic maintenance (defrag, diagnostics, disk scans and other idle tasks) so it no longer wakes the PC or runs while you play.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance'; Name = 'MaintenanceDisabled'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
