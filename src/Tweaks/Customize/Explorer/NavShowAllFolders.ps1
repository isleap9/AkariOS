# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-nav-show-all-folders'
    Name        = 'Show all folders in the navigation pane'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows every folder, including system folders, as its own tree in the File Explorer navigation pane.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'NavPaneShowAllFolders'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
