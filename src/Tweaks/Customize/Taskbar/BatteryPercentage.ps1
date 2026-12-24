# Ported from Chris Titus Tech's winutil (MIT, Copyright (c) 2022 CT Tech Group LLC), config/tweaks.json "WPFToggleBatteryPercentage".
@{
    Id          = 'taskbar-battery-percentage'
    Name        = 'Battery percentage on the taskbar'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Requires    = 'Win11', 'Laptop'
    Explorer    = $true
    Description = 'Shows the remaining battery charge as a percentage on the taskbar battery icon.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'IsBatteryPercentageEnabled'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
