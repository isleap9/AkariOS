# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) NavigationPaneExpand; missing (Windows default) = off.
@{
    Id          = 'explorer-nav-expand-current'
    Name        = 'Navigation pane follows the open folder'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'The navigation pane on the left opens up to the folder you are in, so you always see where it is.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'NavPaneExpandToCurrentFolder'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
