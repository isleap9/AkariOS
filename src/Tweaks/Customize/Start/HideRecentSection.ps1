# From WinMint's Customize catalog: the Recent section of the Windows 11 24H2/25H2/26H2 Start menu.
@{
    Id          = 'start-hide-recent-section'
    Name        = 'Hide the Recent section in Start'
    Section     = 'Customize'
    Category    = 'Start'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11-24H2'
    Explorer    = $true
    Description = 'Hides the Recent section of the Start menu (recently used files and apps). Pair it with the Pinned section and All apps section switches for any layout.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'ShowRecentSection'; Type = 'DWord'; Value = 0; Default = $null }
}
