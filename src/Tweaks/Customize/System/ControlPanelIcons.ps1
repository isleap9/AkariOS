# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# ControlPanelView: Control Panel opens in the large-icons view instead of Category (StartupPage = the icons view,
# AllItemsIconView 0 = large icons). Revert removes both, back to Category.
@{
    Id          = 'system-control-panel-icons'
    Name        = 'Open Control Panel with large icons'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Opens Control Panel with all items shown as large icons instead of the default Category view.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\ControlPanel'; Name = 'StartupPage'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\ControlPanel'; Name = 'AllItemsIconView'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
