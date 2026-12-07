# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\1 Start Menu Taskbar and 2 Start Menu Layout (All apps as a
# list). The grid and the categories come from Raphire's Win11Debloat (MIT) Regfiles/Start_AllApps_Grid and
# Start_AllApps_Category: Start\AllAppsViewMode, 0 categories / 1 grid / 2 list, and 0 is what Windows 11 25H2 starts
# with. Missing is the Default: Windows picks, and 0 behaves the same as missing.
@{
    Id          = 'start-all-apps-view'
    Name        = 'All apps view'
    Section     = 'Customize'
    Category    = 'Start'
    Kind        = 'Choice'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Explorer    = $true
    Description = 'How the All apps list in Start shows: the categories Windows 11 25H2 starts with, a grid of icons, or a plain A to Z list.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'AllAppsViewMode'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'Categories (Windows default)' }
        @{ Value = 1; Label = 'Grid' }
        @{ Value = 2; Label = 'List' }
    )
    Recommended = 2
    Default     = $null
}
