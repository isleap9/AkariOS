# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) FileExplorerCompactMode; missing (Windows default) = the roomier spacing.
@{
    Id          = 'explorer-compact-view'
    Name        = 'Compact view'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'Less space between files and folders in File Explorer, as in Windows 10: more of them fit on screen.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'UseCompactMode'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
