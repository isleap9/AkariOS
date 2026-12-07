# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings (Alt+Tab windows only). The tab
# counts from Raphire's Win11Debloat (MIT) Regfiles/Hide_Tabs_In_Alt_Tab, Show_3_Tabs_In_Alt_Tab, Show_5_Tabs_In_Alt_Tab
# and Show_20_Tabs_In_Alt_Tab: Explorer\Advanced\MultiTaskingAltTabFilter, 3 windows only / 2 three tabs / 1 five / 0
# twenty. Missing is Windows' own pick (the Default).
@{
    Id          = 'system-alt-tab'
    Name        = 'Alt+Tab shows'
    Section     = 'Customize'
    Category    = 'System'
    Kind        = 'Choice'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Explorer    = $true
    Description = 'What Alt+Tab lists besides the open windows: the most recent Edge tabs (3, 5 or 20) or nothing but windows.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'MultiTaskingAltTabFilter'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 3; Label = 'Windows only' }
        @{ Value = 2; Label = 'Open windows and 3 tabs' }
        @{ Value = 1; Label = 'Open windows and 5 tabs' }
        @{ Value = 0; Label = 'Open windows and 20 tabs' }
    )
    Recommended = 3
    Default     = $null
}
