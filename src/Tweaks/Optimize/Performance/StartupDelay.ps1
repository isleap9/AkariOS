# From the native app. Explorer's StartupDelayInMSec (through Akari Dash); Microsoft does not document it.
@{
    Id          = 'performance-startup-delay-off'
    Name        = 'No wait before startup apps'
    Section     = 'Optimize'
    Category    = 'Performance'
    Risk        = 'Safe'
    Reboot      = $true
    Guided      = $false
    Description = 'Apps that start with Windows open right after you sign in instead of a few seconds later. They then compete with the desktop while it loads.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize'; Name = 'StartupDelayInMSec'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
