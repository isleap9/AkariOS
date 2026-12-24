# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) NavigationPaneExpand; missing (Windows default) = off.
@{
    Id          = 'explorer-nav-expand-current'
    Name        = 'Navigation pane follows the open folder'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'Expands the File Explorer navigation pane down to the current folder, so its path is always visible on the left.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'NavPaneExpandToCurrentFolder'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
