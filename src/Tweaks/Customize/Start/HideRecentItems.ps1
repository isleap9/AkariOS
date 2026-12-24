# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings. Also owns the Windows 11
# 24H2/25H2/26H2 Start setting ShowSuggestedFiles, so one card covers recommended files and recent items.
@{
    Id          = 'start-hide-recent-items'
    Name        = 'Hide recent files and recommended items'
    Section     = 'Customize'
    Category    = 'Start'
    Risk        = 'Safe'
    AkariOS     = $true
    Explorer    = $true
    Description = 'No recently opened files in Start, in jump lists, or in File Explorer, including the new Recommended files list on Windows 11 24H2 and newer.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'Start_TrackDocs'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'ShowSuggestedFiles'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
