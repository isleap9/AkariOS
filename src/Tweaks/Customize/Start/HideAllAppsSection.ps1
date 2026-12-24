# From WinMint's Customize catalog: the All apps section of the Windows 11 24H2/25H2/26H2 Start menu.
@{
    Id          = 'start-hide-all-apps-section'
    Name        = 'Hide the All apps section in Start'
    Section     = 'Customize'
    Category    = 'Start'
    Risk        = 'Safe'
    Requires    = 'Win11-24H2'
    Explorer    = $true
    Description = 'Hides the All apps list in the Start menu. Pair it with the Pinned section and Recent section switches for any layout.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'ShowAllAppsSection'; Type = 'DWord'; Value = 0; Default = $null }
}
