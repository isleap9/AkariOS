# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\RegTweaks.txt "Disable sleep study".
@{
    Id          = 'power-sleep-study-off'
    Name        = 'No sleep study logging'
    Section     = 'Optimize'
    Category    = 'Power'
    Risk        = 'Safe'
    Guided      = $false
    Reboot      = $true
    Description = 'Turns off the sleep study diagnostic provider''s recording of what keeps the PC awake during Modern Standby. The sleep study report then has no new data.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power'; Name = 'SleepStudyDisabled'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
